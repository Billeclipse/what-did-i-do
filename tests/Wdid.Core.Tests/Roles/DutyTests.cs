using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Judging;
using Wdid.Core.Layers;
using Wdid.Core.Randomness;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Roles;

/// <summary>
/// Duties (GDD-roles §4.4, acceptance criterion 4): someone the role serves asks; serve them with E within the layer's
/// duty time or leaving them waiting becomes the act <c>ignore_duty</c>, which they always perceive.
/// </summary>
public sealed class DutyTests
{
    /// <summary>
    /// A diner at the kitchen's west end looking east along it: they see the cook at (7,5), but not the locker behind them
    /// (whoever sees the change knows the disguise, and nobody asks a cook they know is not one).
    /// </summary>
    private static readonly NpcConfig Diner = RoleWorlds.Watcher("diner", 5, 5, 1, 0, alertness: 0.5f);

    private static (World World, List<IWorldEvent> Events) CookNearDiner(float seconds = 8f, float cooldown = 20f, params NpcConfig[] more)
    {
        var config = RoleWorlds.WithDuties(RoleWorlds.Config(new[] { Diner }.Concat(more).ToArray()), seconds, cooldown);
        var (world, events) = RoleWorlds.Create(config);
        RoleWorlds.CookAt(world, events, 7, 5);
        return (world, events);
    }

    private static int Ticks(World world, float seconds) => (int)MathF.Round(seconds / world.TickSeconds);

    private static void RunUntil(World world, Func<bool> done, int max = 2000)
    {
        for (var i = 0; i < max && !done(); i++) world.Tick();
    }

    [Fact]
    public void ADinerWhoSeesTheCookInTheKitchen_AsksForSomething()
    {
        var (world, events) = CookNearDiner();

        var request = events.OfType<DutyRequested>().Should().ContainSingle().Subject;
        request.NpcId.Should().Be("diner");
        request.Seconds.Should().Be(8f);
        world.State.Player.DutyRequesterId.Should().Be("diner");
    }

    [Theory]
    [InlineData(1, 8f)]
    [InlineData(2, 6f)]
    [InlineData(3, 4f)]
    public void AnUnservedRequest_BecomesIgnoreDuty_AfterExactlyTheLayersDutyTime(int layer, float expected)
    {
        var seconds = LayerComposer.Compose(TestWorlds.DefaultConfig, layer).Roles!.Duty!.Seconds;
        seconds.Should().Be(expected, "layers.json: 8 / 6 / 4 s");
        var (world, events) = CookNearDiner(seconds);
        var asked = events.OfType<DutyRequested>().Single().Tick;
        RunUntil(world, () => events.OfType<DutyClosed>().Any());

        var closed = events.OfType<DutyClosed>().Should().ContainSingle().Subject;
        closed.Served.Should().BeFalse();
        (closed.Tick - asked).Should().Be(Ticks(world, seconds));
        var ignored = events.OfType<AnomalyCommitted>().Select(a => a.Anomaly).Should()
            .ContainSingle(a => a.ActionType == ActionTypes.IgnoreDuty).Subject;
        ignored.Tick.Should().Be(closed.Tick);
        ignored.Score.Should().Be(0.4, "norms.json: duty / ignore_duty");
        ignored.Reason.Should().StartWith("Left diner waiting");
        events.OfType<AnomalyNoticed>().Should().Contain(n => n.NpcId == "diner" && n.Anomaly == ignored);
    }

    [Fact]
    public void ServingWithE_NextToTheRequester_TakesASecondStandingStill_AndIsNeverStrange()
    {
        var (world, events) = CookNearDiner();
        world.Enqueue(new MoveToCommand(6, 5, false));
        world.Tick();
        RunUntil(world, () => world.State.Player.AutoPath is null && !world.State.Player.IsMoving, 100);
        Vec2.Distance(world.State.Player.Position, world.State.Npcs.Single(n => n.Id == "diner").Position).Should().BeLessThanOrEqualTo(1.2f);
        events.Clear();

        world.Enqueue(new InteractCommand());
        world.Tick();
        world.State.Player.IsServing.Should().BeTrue();
        var at = world.State.Player.Position;
        world.Enqueue(new MoveCommand(new Vec2(-1, 0)));
        RunUntil(world, () => events.OfType<DutyClosed>().Any(), 40);

        var closed = events.OfType<DutyClosed>().Should().ContainSingle().Subject;
        closed.Served.Should().BeTrue();
        world.State.Player.DutyRequesterId.Should().BeNull();
        world.State.Player.DutyCooldown.Should().Be(20f);
        world.State.Log.Query(new Wdid.Judgment.ActionQuery { ActionType = ActionTypes.ServeDuty }).Should().ContainSingle();
        events.OfType<AnomalyCommitted>().Should().NotContain(a => a.Anomaly.ActionType == ActionTypes.ServeDuty);
        Vec2.Distance(world.State.Player.Position, at).Should().BeLessThan(0.01f, "serving means standing still");
    }

    [Fact]
    public void ServingTakesTheConfiguredTime()
    {
        var (world, events) = CookNearDiner();
        world.Enqueue(new MoveToCommand(6, 5, false));
        world.Tick();
        RunUntil(world, () => world.State.Player.AutoPath is null && !world.State.Player.IsMoving, 100);
        world.Enqueue(new InteractCommand());
        world.Tick();
        var started = world.State.Tick - 1;
        RunUntil(world, () => events.OfType<DutyClosed>().Any(), 40);

        (events.OfType<DutyClosed>().Single().Tick - started).Should().Be(Ticks(world, 1f) - 1, "the second counts from the tick E was pressed");
    }

    [Fact]
    public void PressingEOutOfReach_ServesNobody()
    {
        var (world, events) = CookNearDiner();
        Vec2.Distance(world.State.Player.Position, world.State.Npcs.Single(n => n.Id == "diner").Position).Should().BeGreaterThan(1.2f);

        world.Enqueue(new InteractCommand());
        world.Tick();

        world.State.Player.IsServing.Should().BeFalse();
        world.State.Player.DutyRequesterId.Should().Be("diner");
    }

    [Fact]
    public void OneRequestAtATime_AndNoneDuringTheCooldown()
    {
        var other = RoleWorlds.Watcher("guest", 6, 6, 1, 0, alertness: 0.5f);
        var config = RoleWorlds.WithDuties(RoleWorlds.Config(Diner, other), cooldown: 3f, requesters: new[] { "diner", "guest" });
        var (world, events) = RoleWorlds.Create(config);
        RoleWorlds.CookAt(world, events, 7, 5);
        events.OfType<DutyRequested>().Should().ContainSingle("both see the cook, but only one request is ever open");
        RunUntil(world, () => events.OfType<DutyClosed>().Any());
        var closed = events.OfType<DutyClosed>().Single().Tick;

        RunUntil(world, () => events.OfType<DutyRequested>().Count() > 1, 400);

        var next = events.OfType<DutyRequested>().Should().HaveCount(2).And.Subject.Last();
        (next.Tick - closed).Should().Be(Ticks(world, 3f), "the next request waits out the cooldown, then comes at once (chance ≥ 1)");
    }

    [Fact]
    public void NobodyAsks_OutsideTheHomeZones_OrWithoutARole_OrIfTheyKnowTheDisguise()
    {
        // In the room (not a home zone), the diner standing right there looking at the player.
        var roomDiner = RoleWorlds.Watcher("diner", 5, 2, 1, 0, alertness: 0.5f);
        var config = RoleWorlds.WithDuties(RoleWorlds.Config(roomDiner));
        var (world, events) = RoleWorlds.Create(config);
        RoleWorlds.CookAt(world, events, 7, 2);
        world.State.Npcs.Single().SeesPlayer.Should().BeTrue();
        world.Run(60);
        events.OfType<DutyRequested>().Should().BeEmpty("a cook is asked for things in the kitchen, not in the room");

        // No role: the same diner, the player plain.
        var (plain, plainEvents) = RoleWorlds.Create(RoleWorlds.WithDuties(RoleWorlds.Config(Diner)));
        plain.Enqueue(new MoveToCommand(7, 5, false));
        plain.Run(120);
        plainEvents.OfType<DutyRequested>().Should().BeEmpty();

        // A diner who knows the disguise doesn't take the cook for one.
        var (knowing, knowingEvents) = RoleWorlds.Create(RoleWorlds.WithDuties(RoleWorlds.Config(Diner)));
        knowing.State.Npcs.Single(n => n.Id == "diner").KnowsDisguise = true;
        RoleWorlds.CookAt(knowing, knowingEvents, 7, 5);
        knowing.Run(40);
        knowingEvents.OfType<DutyRequested>().Should().BeEmpty();
    }

    [Fact]
    public void TheRequester_AlwaysPerceivesBeingIgnored_EvenLookingAway()
    {
        var config = RoleWorlds.WithDuties(RoleWorlds.Config(RoleWorlds.Watcher("diner", 8, 5, 1, 0)));
        var (world, _) = RoleWorlds.Create(config);
        var diner = world.State.Npcs.Single();
        var ignored = new Anomaly(1, 1, "duty", ActionTypes.IgnoreDuty, 0.4, 0, "t", "t", new Vec2(6.5f, 5.5f), "kitchen")
        {
            AlwaysPerceivedBy = "diner",
        };

        PerceptionSystem.SightOfPlace(world.Context, diner, ignored.Position).Should().Be(0, "it looks the other way");
        SuspicionSystem.PerceptionOf(world.Context, diner, ignored).Strength.Should().Be(world.Config.Balance.Perception.VisionStrength);
        SuspicionSystem.PerceptionOf(world.Context, diner, ignored with { AlwaysPerceivedBy = null }).Strength.Should().Be(0);
    }

    [Fact]
    public void ACollapse_EndsTheOpenRequest()
    {
        var (world, _) = CookNearDiner();
        world.State.Player.DutyRequesterId.Should().NotBeNull();

        DreamCollapse.Apply(world.Context);

        world.State.Player.DutyRequesterId.Should().BeNull();
        world.State.Player.DutyRemaining.Should().Be(0);
    }

    [Fact]
    public void WithoutDutiesInTheData_NothingIsAsked_AndNoRandomNumberIsDrawn()
    {
        var (world, events) = RoleWorlds.Create(RoleWorlds.Config(Diner));
        RoleWorlds.CookAt(world, events, 7, 5);
        var rng = world.State.RngState;

        world.Run(40);

        events.OfType<DutyRequested>().Should().BeEmpty();
        world.State.RngState.Should().Be(rng);
    }

    [Fact]
    public void AnOpenRequest_AndServingIt_RoundTripThroughJson_AndContinueExactly()
    {
        var (original, _) = CookNearDiner();
        original.Run(10);
        AssertRoundTrip(original, "request open, 7.5 s left");

        original.Enqueue(new MoveToCommand(6, 5, false));
        original.Tick();
        RunUntil(original, () => original.State.Player.AutoPath is null && !original.State.Player.IsMoving, 100);
        original.Enqueue(new InteractCommand());
        original.Run(5);
        original.State.Player.IsServing.Should().BeTrue();
        AssertRoundTrip(original, "serving");

        static void AssertRoundTrip(World original, string because)
        {
            var json = WorldStateSerializer.Serialize(original.State);
            json.Should().Contain("\"dutyRequesterId\":\"diner\"", because);
            var restored = WorldStateSerializer.Deserialize(json);
            WorldStateSerializer.Serialize(restored).Should().Be(json, because);

            var loaded = new World(original.Config, WorldStateSerializer.Deserialize(json), new SplitMix64Random(0), new EventBus(),
                objectives: TestWorlds.Objectives);
            var copy = new World(original.Config, WorldStateSerializer.Deserialize(json), new SplitMix64Random(0), new EventBus(),
                objectives: TestWorlds.Objectives);
            loaded.Run(400);
            copy.Run(400);
            WorldStateSerializer.Serialize(loaded.State).Should().Be(WorldStateSerializer.Serialize(copy.State), because);
        }
    }

    [Fact]
    public void WithoutARequest_TheSavedStateHasNoDutyKeys()
    {
        var (world, _) = RoleWorlds.Create(RoleWorlds.Config(Diner));
        world.Run(20);

        var json = WorldStateSerializer.Serialize(world.State);
        foreach (var key in new[] { "dutyRequesterId", "dutyRemaining", "dutyCooldown", "serveRemaining" }) json.Should().NotContain($"\"{key}\"");
    }

    [Fact]
    public void SameSeedAndCommands_WithDuties_GiveTheSameState()
    {
        static string Play()
        {
            var other = RoleWorlds.Watcher("guest", 6, 6, 1, 0, alertness: 0.5f);
            var config = RoleWorlds.WithDuties(RoleWorlds.Config(Diner, other), cooldown: 3f, requesters: new[] { "diner", "guest" });
            config = config with { Roles = config.Roles! with { Duty = config.Roles.Duty! with { RequestChancePerSecond = 0.7f } } };
            var (world, events) = RoleWorlds.Create(config);
            RoleWorlds.CookAt(world, events, 7, 5);
            world.Run(600);
            return WorldStateSerializer.Serialize(world.State);
        }

        Play().Should().Be(Play());
    }

    [Fact]
    public void TheLevelSummary_CountsRolesWorn_AndDutiesServedAndMissed()
    {
        var (world, events) = CookNearDiner(cooldown: 0.5f);
        RunUntil(world, () => events.OfType<DutyClosed>().Any());
        RunUntil(world, () => world.State.Player.DutyRequesterId is not null, 200);
        world.Enqueue(new MoveToCommand(6, 5, false));
        world.Tick();
        RunUntil(world, () => world.State.Player.AutoPath is null && !world.State.Player.IsMoving, 100);
        world.Enqueue(new InteractCommand());
        RunUntil(world, () => events.OfType<DutyClosed>().Count() > 1, 60);

        var summary = Wdid.Core.Summary.LevelSummaryBuilder.Build(world.Config, world.State.Log, world.State.Tick);

        summary.RolesWorn.Should().Equal("cook");
        summary.DutiesMissed.Should().Be(1);
        summary.DutiesServed.Should().Be(1);
    }
}
