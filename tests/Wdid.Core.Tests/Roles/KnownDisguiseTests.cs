using Wdid.Core.Commands;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Judging;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Roles;

/// <summary>
/// An NPC that saw the player change judges them by their own norms — the role gives nothing in front of it — and every
/// act it perceives counts twice; everyone else goes by the role (GDD-roles §4.3, acceptance criterion 3).
/// </summary>
public sealed class KnownDisguiseTests
{
    private static NpcState Npc(World world, string id) => world.State.Npcs.Single(n => n.Id == id);

    private static Anomaly Act(double score, double? plain, string action = "run") =>
        new(1, 1, "pace", action, score, 0, "test", "test", new Vec2(4.5f, 2.5f), "room") { PlainScore = plain };

    /// <summary>Two identical NPCs that see the act equally well; only "knower" saw the player change.</summary>
    private static (World World, List<IWorldEvent> Events) TwoWitnesses(float sight = 0.5f)
    {
        var config = RoleWorlds.Config(RoleWorlds.Watcher("knower", 6, 1, 0, 1, alertness: 0.5f),
            RoleWorlds.Watcher("fooled", 7, 1, 0, 1, alertness: 0.5f));
        var (world, events) = RoleWorlds.Create(config);
        Npc(world, "knower").KnowsDisguise = true;
        foreach (var npc in world.State.Npcs) world.Context.Frame.SightOfPlayer[npc.Id] = sight;
        return (world, events);
    }

    [Fact]
    public void AnActTheRoleDoesNotChange_CountsTwiceForTheNpcThatKnows()
    {
        var (world, _) = TwoWitnesses();

        SuspicionSystem.Perceive(world.Context, Act(score: 0.3, plain: 0.3));

        var fooled = Npc(world, "fooled").Suspicion;
        fooled.Should().BeGreaterThan(0);
        Npc(world, "knower").Suspicion.Should().BeApproximately(2 * fooled, 1e-6f);
    }

    [Fact]
    public void AnActNormalForTheRole_IsNothingToTheFooled_AndItsOwnWeightTwiceToTheKnower()
    {
        var (world, events) = TwoWitnesses();
        var cfg = world.Config.Balance.Suspicion;

        SuspicionSystem.Perceive(world.Context, Act(score: 0, plain: 0.4));

        Npc(world, "fooled").Suspicion.Should().Be(0);
        Npc(world, "fooled").Wariness.Should().Be(0, "nothing strange happened as far as it can tell");
        Npc(world, "knower").Suspicion.Should().BeApproximately(0.4f * 0.5f * 0.5f * cfg.Gain * 2f, 1e-6f);
        events.OfType<AnomalyNoticed>().Should().ContainSingle().Which.NpcId.Should().Be("knower");
    }

    [Fact]
    public void AHeavyActNormalForTheRole_ShocksOnlyTheKnower()
    {
        var (world, events) = TwoWitnesses(sight: 1f);

        SuspicionSystem.Perceive(world.Context, Act(score: 0, plain: 0.8, action: ActionTypes.EnterZone));

        Npc(world, "knower").Suspicion.Should().BeGreaterThanOrEqualTo(world.Config.Balance.Suspicion.ShockSuspicion);
        events.OfType<AnomalyNoticed>().Single(n => n.NpcId == "knower").Shocked.Should().BeTrue("it judges the act at its own weight, 0.8");
        Npc(world, "fooled").Suspicion.Should().BeLessThan(world.Config.Balance.Suspicion.ShockSuspicion, "only the knower's alarm can reach it");
    }

    [Fact]
    public void WithoutARoleWorn_KnowingChangesNothing()
    {
        var (world, _) = TwoWitnesses();

        SuspicionSystem.Perceive(world.Context, Act(score: 0.3, plain: null));

        Npc(world, "knower").Suspicion.Should().Be(Npc(world, "fooled").Suspicion);
    }

    [Fact]
    public void ThroughThePipeline_TheWatcherWhoSawTheChange_SeesThroughTheCook_TheOtherDoesNot()
    {
        // "watcher" looks down at the locker and on into the kitchen; "fooled" stands in the kitchen looking up its corner.
        var config = RoleWorlds.Config(RoleWorlds.Watcher("watcher", 2, 1, 0, 1), RoleWorlds.Watcher("fooled", 8, 6, 0, -1));
        var (world, events) = RoleWorlds.Create(config);
        RoleWorlds.PutOn(world);
        Npc(world, "watcher").KnowsDisguise.Should().BeTrue();
        Npc(world, "fooled").KnowsDisguise.Should().BeFalse();
        events.Clear();

        world.Enqueue(new HideCommand());
        world.Enqueue(new MoveToCommand(7, 5, false));
        world.Run(80);

        world.State.Player.ZoneId.Should().Be("kitchen");
        var kitchenActs = events.OfType<AnomalyCommitted>().Select(a => a.Anomaly)
            .Where(a => a.ActionType is ActionTypes.EnterZone or ActionTypes.InZone).ToList();
        kitchenActs.Should().NotBeEmpty().And.OnlyContain(a => a.Score == 0 && a.PlainScore > 0,
            "a cook in the kitchen is normal — unless you saw them change");
        var noticed = events.OfType<AnomalyNoticed>().Where(n => kitchenActs.Contains(n.Anomaly)).ToList();
        noticed.Should().NotBeEmpty().And.OnlyContain(n => n.NpcId == "watcher");
        events.OfType<AnomalyNoticed>().Should().NotContain(n => n.NpcId == "fooled",
            "whatever it gains comes second-hand, from the watcher's alarm or gossip — they spread suspicion, not the truth");
        Npc(world, "fooled").KnowsDisguise.Should().BeFalse();
    }

    [Fact]
    public void LeavingTheHomeZones_InTheUniform_IsStrangeToEveryone()
    {
        var (world, events) = RoleWorlds.Create(RoleWorlds.Config());
        RoleWorlds.PutOn(world);
        world.Enqueue(new HideCommand());
        world.Enqueue(new MoveToCommand(7, 5, false));
        world.Run(80);
        events.Clear();

        world.Enqueue(new MoveToCommand(2, 2, false));
        world.Run(80);

        var act = events.OfType<AnomalyCommitted>().Select(a => a.Anomaly).Should()
            .ContainSingle(a => a.ActionType == ActionTypes.OutOfRoleZone).Subject;
        act.Score.Should().Be(0.3, "the cook's uniform in a room that is not a kitchen");
        act.PlainScore.Should().Be(0.3, "the role gives nothing outside its home zones");
        act.Reason.Should().StartWith("Wore a cook's uniform in a quiet room");
    }
}
