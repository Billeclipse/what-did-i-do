using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Judging;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

/// <summary>
/// Playtest 2: real players spread their acts over many witnesses, so nobody ever saw enough to turn hostile. One heavy
/// act seen clearly must matter on its own (witness shock) and to the people around the witness (alarm).
/// </summary>
public sealed class WitnessShockTests
{
    // Two rooms with a solid wall (x = 10) between them; nobody in the right room has a line to the left one.
    private static readonly string[] TwoRooms =
    {
        "###############",
        "#.........#...#",
        "#.........#...#",
        "###############",
    };

    private static readonly Vec2 ActPosition = new(7.5f, 2.5f);

    private static Anomaly Act(double weight, double loudness = 0, string type = ActionTypes.TakeItem) =>
        new(1, 1, "conformity", type, weight, loudness, "test", "test", ActPosition, "room");

    /// <summary>
    /// A dreamy witness (alertness 0.25, so the plain gain stays far below the shock floor) next to the act, a bystander
    /// 3 tiles from the witness, one 7 tiles away, one behind the wall and the mission contact standing right beside it.
    /// </summary>
    private static (World World, List<IWorldEvent> Events) Room(Func<SuspicionConfig, SuspicionConfig>? suspicion = null)
    {
        var npcs = new[]
        {
            TestWorlds.Npc("witness", 8, 1, alertness: 0.25f),
            TestWorlds.Npc("bystander", 5, 2),
            TestWorlds.Npc("far_away", 1, 1),
            TestWorlds.Npc("behind_wall", 12, 1),
            TestWorlds.Npc("contact", 9, 1) with { Contact = true },
        };
        var result = TestWorlds.Create(TestWorlds.Custom(TwoRooms, 7, 2, npcs: npcs,
            balance: b => suspicion is null ? b : b with { Suspicion = suspicion(b.Suspicion) }));
        result.World.Tick();
        result.Events.Clear();
        return result;
    }

    /// <summary>Lets only the witness perceive the act, with the given sight strength (the others see nothing of it).</summary>
    private static void Perceive(World world, Anomaly act, float witnessSight)
    {
        foreach (var npc in world.State.Npcs) world.Context.Frame.SightOfPlayer[npc.Id] = npc.Id == "witness" ? witnessSight : 0f;
        SuspicionSystem.Perceive(world.Context, act);
    }

    private static NpcState Npc(World world, string id) => world.State.Npcs.Single(n => n.Id == id);

    [Fact]
    public void OneHeavyActSeenClearly_LiftsTheWitnessToTheShockFloor()
    {
        var (world, events) = Room();
        var cfg = world.Config.Balance.Suspicion;

        Perceive(world, Act(weight: 1.0), witnessSight: 1f);

        Npc(world, "witness").Suspicion.Should().Be(cfg.ShockSuspicion, "the plain gain (1.0 × 1 × 0.25 × gain) is far below the floor");
        var noticed = events.OfType<AnomalyNoticed>().Should().ContainSingle().Subject;
        noticed.Shocked.Should().BeTrue();
        noticed.Gain.Should().Be(cfg.ShockSuspicion, "the event explains the whole rise, shock included");
    }

    [Theory]
    [InlineData(0.5, 1f, "a light act never shocks, however clearly it is seen")]
    [InlineData(1.0, 0.5f, "a heavy act glimpsed at the edge of vision does not shock")]
    public void LightOrBarelySeenActs_OnlyAddThePlainGain(double weight, float sight, string because)
    {
        var (world, events) = Room();
        var cfg = world.Config.Balance.Suspicion;

        Perceive(world, Act(weight), sight);

        Npc(world, "witness").Suspicion.Should().BeApproximately((float)weight * sight * 0.25f * cfg.Gain, 1e-5f, because);
        events.OfType<AnomalyNoticed>().Should().ContainSingle().Which.Shocked.Should().BeFalse();
        events.OfType<AlarmRaised>().Should().BeEmpty();
    }

    [Fact]
    public void AHeavyActThatIsOnlyHeard_NeverShocks()
    {
        // Even with the strength bar on the floor: hearing a crash is not seeing who did it.
        var (world, events) = Room(s => s with { ShockMinStrength = 0.01f });

        Perceive(world, Act(weight: 1.0, loudness: 1.0), witnessSight: 0f);

        var noticed = events.OfType<AnomalyNoticed>().Where(n => n.NpcId == "witness").Should().ContainSingle().Subject;
        noticed.Heard.Should().BeTrue();
        noticed.Shocked.Should().BeFalse();
        Npc(world, "witness").Suspicion.Should().BeLessThan(world.Config.Balance.Suspicion.ShockSuspicion);
        events.OfType<AlarmRaised>().Should().BeEmpty();
    }

    [Theory]
    [InlineData(2f, true)]
    [InlineData(1f, false)]
    public void ABend_ShocksByEar_OnlyWithinItsRadius(float radius, bool shocks)
    {
        // The witness stands 1.4 tiles away with its back turned: the groan alone gives the player away, if it is close enough.
        var (world, events) = Room(s => s with { BendShockHearingRadius = radius });

        Perceive(world, Act(weight: 1.0, loudness: 1.0, type: ActionTypes.Bend), witnessSight: 0f);

        var noticed = events.OfType<AnomalyNoticed>().Where(n => n.NpcId == "witness").Should().ContainSingle().Subject;
        noticed.Heard.Should().BeTrue();
        noticed.Shocked.Should().Be(shocks);
    }

    [Fact]
    public void AShock_IsAFloor_ItNeverLowersOrReplacesTheGain()
    {
        var (world, _) = Room();
        var witness = Npc(world, "witness");
        witness.Suspicion = 0.7f;

        Perceive(world, Act(weight: 1.0), witnessSight: 1f);

        witness.Suspicion.Should().BeApproximately(0.7f + (0.25f * world.Config.Balance.Suspicion.Gain), 1e-5f);
    }

    [Fact]
    public void AShockedWitness_AlarmsOnlyNpcsNearbyWithAClearLineToIt()
    {
        var (world, events) = Room();
        var cfg = world.Config.Balance.Suspicion;

        Perceive(world, Act(weight: 1.0), witnessSight: 1f);

        var bystander = Npc(world, "bystander");
        bystander.Suspicion.Should().BeApproximately(cfg.AlertShare * cfg.ShockSuspicion, 1e-5f, "it saw nothing itself: it gets a share of the witness's suspicion");
        bystander.Wariness.Should().Be(1, "an alerted NPC reacts faster to what it sees next");
        bystander.LastKnownPlayerPosition.Should().Be(ActPosition, "it knows where to look");
        Npc(world, "far_away").Suspicion.Should().Be(0, "7 tiles is beyond the alert radius");
        Npc(world, "behind_wall").Suspicion.Should().Be(0, "a wall is between them");
        Npc(world, "contact").Suspicion.Should().Be(0, "the mission contact never turns on the player");
        var alarm = events.OfType<AlarmRaised>().Should().ContainSingle().Subject;
        alarm.Should().BeEquivalentTo(new { NpcId = "bystander", WitnessId = "witness" });
        alarm.Amount.Should().BeApproximately(bystander.Suspicion, 1e-5f);
    }

    [Fact]
    public void AnAlarm_NeverLiftsAnyoneAboveTheWitness()
    {
        var (world, events) = Room();
        var cfg = world.Config.Balance.Suspicion;
        Npc(world, "bystander").Suspicion = cfg.ShockSuspicion - 0.1f; // + share would overshoot the witness
        Npc(world, "far_away").Position = new Vec2(6.5f, 1.5f);         // now in range, and already more suspicious
        Npc(world, "far_away").Suspicion = 0.9f;

        Perceive(world, Act(weight: 1.0), witnessSight: 1f);

        Npc(world, "bystander").Suspicion.Should().Be(Npc(world, "witness").Suspicion);
        Npc(world, "far_away").Suspicion.Should().Be(0.9f, "second-hand alarm teaches nothing to someone who already knows more");
        events.OfType<AlarmRaised>().Should().ContainSingle().Which.NpcId.Should().Be("bystander");
    }

    [Fact]
    public void WithoutAnAlertRadius_AShockStaysWithItsWitness()
    {
        var (world, events) = Room(s => s with { AlertRadius = 0 });

        Perceive(world, Act(weight: 1.0), witnessSight: 1f);

        Npc(world, "witness").Suspicion.Should().Be(world.Config.Balance.Suspicion.ShockSuspicion);
        Npc(world, "bystander").Suspicion.Should().Be(0);
        events.OfType<AlarmRaised>().Should().BeEmpty();
    }

    [Fact]
    public void DataWithoutTheShockKeys_BehavesAsBeforeTheyExisted()
    {
        // Playtest snapshots from before the mechanic load with every key at 0: a loose replay's reference must not shock.
        var (world, events) = Room(s => s with { ShockSuspicion = 0, ShockMinWeight = 0, ShockMinStrength = 0, AlertRadius = 0, AlertShare = 0 });

        Perceive(world, Act(weight: 1.0), witnessSight: 1f);

        Npc(world, "witness").Suspicion.Should().BeApproximately(0.25f * world.Config.Balance.Suspicion.Gain, 1e-5f);
        events.OfType<AnomalyNoticed>().Should().ContainSingle().Which.Shocked.Should().BeFalse();
        Npc(world, "bystander").Suspicion.Should().Be(0);
    }

    [Fact]
    public void OneBlatantTheftInPlainSight_MakesEvenADreamyWitnessSuspicious()
    {
        // The whole pipeline, as a player meets it: one theft, one inattentive onlooker three tiles away.
        var rows = new[] { "#########", "#.......#", "#########" };
        var items = new[] { new ItemConfig { Id = "gem", Name = "gem", X = 2, Y = 1, TheftScore = 1.0 } };
        var (world, events) = TestWorlds.Create(TestWorlds.Custom(rows, 1, 1, npcs: new[] { TestWorlds.Npc("dreamy", 5, 1, alertness: 0.25f) }, items: items));
        world.State.Npcs[0].Facing = new Vec2(-1, 0);
        world.Enqueue(new TakeItemCommand());

        world.Run((int)(2 / world.TickSeconds));

        events.OfType<AnomalyNoticed>().Should().Contain(n => n.Shocked);
        world.State.Npcs[0].Suspicion.Should().BeGreaterThanOrEqualTo(world.Config.Balance.Suspicion.ShockSuspicion - 0.01f);
        world.State.Npcs[0].Mood.Should().Be(NpcMood.Suspicious, "before, this witness shrugged it off at 0.1");
    }
}
