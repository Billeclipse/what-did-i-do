using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

public sealed class HostilityAndHidingTests
{
    // Corridor with a wall stub: the player can duck behind (8,1)-(8,2) and hide in the bush at (10,1).
    private static readonly string[] Rows =
    {
        "##############",
        "#.......#....#",
        "#.......#....#",
        "#............#",
        "##############",
    };

    private static readonly HidingSpotConfig Bush = new() { Id = "bush", Kind = "bush", X = 10, Y = 1, HideAnomaly = 0.35 };
    private static readonly HidingSpotConfig FarBush = new() { Id = "far_bush", Kind = "bush", X = 12, Y = 3, HideAnomaly = 0.35 };

    private static (World World, List<IWorldEvent> Events) Setup(NpcConfig[] npcs, HidingSpotConfig[]? spots = null,
        Func<BalanceConfig, BalanceConfig>? balance = null) =>
        TestWorlds.Create(TestWorlds.Custom(Rows, 10, 2, npcs: npcs, spots: spots ?? new[] { Bush }, balance: balance));

    private static void MakeHostile(WorldContext ctx, NpcState npc)
    {
        npc.Suspicion = 0.95f;
        NpcBehaviourSystem.ChangeMood(ctx, npc, NpcMood.Hostile);
    }

    [Fact]
    public void HiddenPlayer_NotSeen_RaisesNoSuspicion_AndHidingIsNotPunishedWhenUnseen()
    {
        var (world, events) = Setup(new[] { TestWorlds.Npc("n", 2, 2) });
        world.State.Npcs[0].Facing = new Vec2(-1, 0); // looking away
        world.Enqueue(new HideCommand());
        world.Tick();

        world.State.Player.Hidden.Should().BeTrue();
        world.State.Npcs[0].Facing = new Vec2(1, 0);
        world.Run(100);

        events.OfType<AnomalyNoticed>().Should().BeEmpty();
        world.State.Npcs[0].Suspicion.Should().Be(0);
        world.State.Npcs[0].SeesPlayer.Should().BeFalse();
    }

    [Fact]
    public void BeingSeenDivingIntoABush_IsNoticed()
    {
        var (world, events) = Setup(new[] { TestWorlds.Npc("n", 12, 2) });
        world.State.Npcs[0].Facing = new Vec2(-1, 0);
        world.Tick();
        world.Enqueue(new HideCommand());
        world.Tick();

        events.OfType<AnomalyNoticed>().Should().ContainSingle().Which.Anomaly.NormId.Should().Be("conformity");
        world.State.Npcs[0].LastKnownPlayerPosition.Should().Be(new GridPos(10, 1).Center);
    }

    [Fact]
    public void Hiding_IsRefusedWhileAHostileNpcWatches_OrWithNoSpotInReach()
    {
        var (world, events) = Setup(new[] { TestWorlds.Npc("n", 12, 2) });
        var npc = world.State.Npcs[0];
        MakeHostile(world.Context, npc);
        npc.Facing = new Vec2(-1, 0);
        world.Tick();
        world.Enqueue(new HideCommand());
        world.Tick();
        world.State.Player.Hidden.Should().BeFalse();

        world.State.Player.Position = new Vec2(1.5f, 3.5f);
        world.Enqueue(new HideCommand());
        world.Tick();

        events.OfType<HideRefused>().Should().HaveCount(2);
    }

    [Fact]
    public void HostileNpc_ChasesAndPushesThePlayerBack_RaisingTension()
    {
        var (world, events) = Setup(new[] { TestWorlds.Npc("n", 5, 2) });
        var npc = world.State.Npcs[0];
        world.State.Player.Position = new Vec2(2.5f, 2.5f);
        npc.Facing = new Vec2(-1, 0);
        MakeHostile(world.Context, npc);

        world.Run(40);

        var attack = events.OfType<PlayerAttacked>().Should().NotBeEmpty().And.Subject.First();
        attack.Push.X.Should().BeLessThan(0, "the player is pushed away from the attacker");
        world.State.Dream.AttackPressure.Should().BeGreaterThan(0);
        world.State.Dream.HostileEpisodes.Should().Be(1);
        events.OfType<DreamTurnedHostile>().Should().ContainSingle();
    }

    [Fact]
    public void NpcThatLosesSight_GoesSearching()
    {
        var (world, events) = Setup(new[] { TestWorlds.Npc("n", 2, 2) }, new[] { Bush });
        var npc = world.State.Npcs[0];
        npc.Facing = new Vec2(-1, 0);
        MakeHostile(world.Context, npc);
        world.State.Player.Position = new Vec2(10.5f, 1.5f);
        npc.LastKnownPlayerPosition = new Vec2(7.5f, 2.5f);
        world.Enqueue(new HideCommand());
        world.Tick();
        world.State.Player.Hidden.Should().BeTrue("the hostile NPC was not looking");

        world.Run((int)(world.Config.Balance.States.LoseSightSeconds / world.TickSeconds) + 20);

        events.OfType<NpcStateChanged>().Should().Contain(e => e.From == NpcMood.Hostile && e.To == NpcMood.Searching);
    }

    [Fact]
    public void SearchingNpc_ChecksNearbySpots_AndFindsTheHiddenPlayer()
    {
        var always = (BalanceConfig b) => b with { States = b.States with { SearchCheckChance = 1f } };
        var (world, events) = Setup(new[] { TestWorlds.Npc("n", 2, 3) }, new[] { Bush }, always);
        var npc = world.State.Npcs[0];
        world.State.Player.Position = new Vec2(10.5f, 1.5f);
        world.Enqueue(new HideCommand());
        world.Tick();
        npc.Suspicion = 0.95f;
        npc.LastKnownPlayerPosition = new Vec2(9.5f, 2.5f);
        NpcBehaviourSystem.ChangeMood(world.Context, npc, NpcMood.Searching);

        world.Run(300);

        events.OfType<PlayerLeftHiding>().Should().ContainSingle().Which.Forced.Should().BeTrue();
        world.State.Player.Hidden.Should().BeFalse();
        events.OfType<NpcStateChanged>().Should().Contain(e => e.From == NpcMood.Searching && e.To == NpcMood.Hostile);
    }

    [Fact]
    public void SearchingNpc_ThatChecksAnotherSpot_DoesNotFindThePlayer()
    {
        var always = (BalanceConfig b) => b with { States = b.States with { SearchCheckChance = 1f, SearchRadius = 2f } };
        var (world, events) = Setup(new[] { TestWorlds.Npc("n", 2, 3) }, new[] { Bush, FarBush }, always);
        var npc = world.State.Npcs[0];
        world.State.Player.Position = new Vec2(12.5f, 3.5f);
        world.Enqueue(new HideCommand());
        world.Tick();
        world.State.Player.HidingSpotId.Should().Be("far_bush");
        npc.Suspicion = 0.95f;
        npc.LastKnownPlayerPosition = new Vec2(10.5f, 1.5f); // only "bush" is within the search radius
        NpcBehaviourSystem.ChangeMood(world.Context, npc, NpcMood.Searching);

        world.Run(300);

        world.State.Player.Hidden.Should().BeTrue();
        events.OfType<PlayerLeftHiding>().Should().BeEmpty();
    }

    [Fact]
    public void TensionAtMaximum_CollapsesTheDream_AndRespawnsAtCheckpoint()
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig);
        world.State.Player.Position = new Vec2(9.5f, 9.5f);
        world.Tick();
        world.Enqueue(new InteractCommand());
        world.Tick(); // step 2 begins: checkpoint at the counter, coffee in hand
        world.State.Player.Inventory.Add("kitchen_key");
        world.State.Items.Single(i => i.Id == "kitchen_key").CarriedBy = ActorIds.Player;
        world.State.Player.Position = new Vec2(17.5f, 2.5f);
        world.Enqueue(new TakeItemCommand("briefcase"));
        world.Tick();
        world.State.Mission.StepIndex.Should().Be(2);
        var checkpoint = world.State.Mission.Checkpoint;
        world.State.Player.Position = new Vec2(30.5f, 15.5f);
        foreach (var n in world.State.Npcs) n.Suspicion = 1f;
        world.State.Dream.AttackPressure = 100;

        world.Tick();

        events.OfType<DreamCollapsed>().Should().ContainSingle();
        world.State.Player.Position.Should().Be(checkpoint);
        world.State.Player.Inventory.Should().BeEquivalentTo("coffee", "kitchen_key", "briefcase");
        world.Map.TileAt(checkpoint).ZoneId.Should().NotBe("kitchen");
        var residual = world.Config.Balance.Tension.CollapseResidualSuspicion;
        world.State.Npcs.Should().OnlyContain(n => n.Mood == NpcMood.Uneasy && n.Suspicion == residual,
            "the town calms down but remembers: everyone keeps the residual suspicion and comes back Uneasy");
        world.State.Npcs.Should().OnlyContain(n => n.LastKnownPlayerPosition == null && !n.SeesPlayer);
        world.State.Dream.Tension.Should().Be(0);
        world.State.Mission.StepIndex.Should().Be(2, "progress is kept: the player restarts the current step");
    }
}
