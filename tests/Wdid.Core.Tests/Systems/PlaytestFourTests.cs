using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Layers;
using Wdid.Core.Missions;
using Wdid.Core.Recording;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

/// <summary>
/// Milestone P2.1: what playtest 4 (<c>playtests/2026-12-22b</c>) found broken. A step can always be finished after a
/// chase, wherever it ended; uniforms hang where they are of use; one act counts once.
/// </summary>
public sealed class PlaytestFourTests
{
    private static readonly GameConfig Config = TestWorlds.DefaultConfig;
    private static readonly ulong[] Seeds = { 1, 2, 3, 4, 5, 7 };

    private static int Ticks(double seconds) => (int)Math.Round(seconds / Config.Balance.Simulation.TickSeconds);

    // ---- no step can be missed for good

    private static (World World, List<IWorldEvent> Events) AtStep(string id, params string[] holding)
    {
        var (world, events) = TestWorlds.Create(Config, 7);
        world.State.Mission.StepIndex = Config.Mission.Steps.ToList().FindIndex(s => s.Id == id);
        world.State.Player.Inventory.AddRange(holding);
        return (world, events);
    }

    private static void Put(World world, GridPos tile)
    {
        world.State.Player.Position = tile.Center;
        world.State.Player.ZoneId = world.Map.TileAt(tile).ZoneId;
    }

    /// <summary>One tick with someone hunting: whatever is done in it must not finish a step.</summary>
    private static void HuntedTick(World world, List<IWorldEvent> events, params ICommand[] commands)
    {
        world.State.Npcs[0].Mood = NpcMood.Hostile;
        world.State.Npcs[0].Suspicion = 1f;
        world.State.Dream.IsHostile = true;
        foreach (var c in commands) world.Enqueue(c);
        world.Tick();
        world.State.Dream.IsHostile.Should().BeTrue();
        events.OfType<MissionStepCompleted>().Should().BeEmpty("the dream lets nothing finish while it hunts");
    }

    /// <summary>Runs on with a town that has forgotten everything, until <paramref name="done"/> or the time is up.</summary>
    private static void CalmUntil(World world, Func<bool> done, double seconds)
    {
        for (var i = Ticks(seconds); i > 0 && !done(); i--)
        {
            foreach (var n in world.State.Npcs) (n.Suspicion, n.Mood) = (0, NpcMood.Friendly);
            world.Tick();
        }
    }

    private static GridPos TileIn(string zone) => ObjectiveValidation.Create(Config).ReachableZoneTiles(zone).First();

    public static TheoryData<string> Zones
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var zone in Config.Level.Zones) data.Add(zone.Id);
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Zones))]
    public void WithTheBriefcase_CalmingDownAnywhere_TheMissionGoesOnForwards(string zone)
    {
        var (world, events) = AtStep("leave_quietly", "coffee", "briefcase");
        Put(world, TileIn(zone));
        HuntedTick(world, events);

        CalmUntil(world, () => false, 0.1);
        var inside = Config.Level.Zones.Single(z => z.Id == zone).Tags.Contains("indoor") && zone is "cafe" or "cafe_queue" or "kitchen" or "restroom";
        world.Context.CurrentStep.Id.Should().Be(inside ? "leave_quietly" : zone == "train" ? world.Context.CurrentStep.Id : "catch_train");

        // From here on only forwards: to the train, never back to the street.
        world.Enqueue(new MoveToCommand(TileIn("train").X, TileIn("train").Y, false));
        CalmUntil(world, () => world.Context.CurrentStep.Id == "hand_over", 150);
        world.Context.CurrentStep.Id.Should().Be("hand_over");
    }

    [Fact]
    public void OrderingWhileHunted_CountsOnceItIsCalm()
    {
        var (world, events) = AtStep("order_coffee");
        var counter = Config.Level.Props.Single(p => p.Id == "counter");
        Put(world, ObjectiveValidation.Create(Config).ReachableTilesWithin(counter.X, counter.Y, 1.2f).First());
        HuntedTick(world, events, new InteractCommand());
        world.State.Player.Inventory.Should().Contain("coffee");

        CalmUntil(world, () => false, 0.1);

        world.Context.CurrentStep.Id.Should().Be("find_briefcase");
    }

    [Fact]
    public void HandingOverWhileHunted_KeepsTheBriefcase_AndCanBeDoneAgain()
    {
        var (world, events) = AtStep("hand_over", "briefcase");
        world.State.Mission.TrainPresent = true; // the contact comes with the train
        world.Tick();
        var contact = Config.Level.Npcs.Single(n => n.Contact);
        Put(world, ObjectiveValidation.Create(Config).ReachableTilesWithin(contact.X, contact.Y, 1.2f).First());
        HuntedTick(world, events, new InteractCommand());
        world.State.Player.Inventory.Should().Contain("briefcase");

        CalmUntil(world, () => false, 1);
        world.Enqueue(new InteractCommand());
        CalmUntil(world, () => world.State.Mission.Completed, 1);

        world.State.Mission.Completed.Should().BeTrue();
    }

    [Fact]
    public void EveryStep_HasAPlaceToPointAt()
    {
        var (world, _) = TestWorlds.Create(Config, 7);
        for (var i = 0; i < Config.Mission.Steps.Count; i++)
        {
            world.State.Mission.StepIndex = i;
            world.GoalTiles().Should().NotBeEmpty(Config.Mission.Steps[i].Id);
        }
    }

    // ---- uniforms

    [Fact]
    public void AUniformBehindWhatItOpens_IsReported()
    {
        var layers = Config.Layers!.Layers.ToList();
        layers[1] = layers[1] with { Roles = layers[1].Roles! with { UniformSpots = new Dictionary<string, IReadOnlyList<string>> { ["waiter"] = new[] { "phone_booth" }, ["conductor"] = new[] { "platform_crowd" } } } };

        ConfigValidator.Validate(Config).Should().BeEmpty();
        ConfigValidator.Validate(Config with { Layers = Config.Layers with { Layers = layers } })
            .Should().Contain(e => e.Contains("platform_crowd") && e.Contains("what the uniform opens"));
    }

    public static TheoryData<int> AllLayers => new() { 1, 2, 3 };

    /// <summary>Longest time (seconds) in which nobody looks at the spot, over a minute and a half of a town left alone.</summary>
    private static double LongestUnwatched(int layer, ulong seed, string spotId)
    {
        var world = World.CreateNew(Config, seed, startLayer: layer);
        var spot = Config.Level.HidingSpots.Single(s => s.Id == spotId);
        var place = new GridPos(spot.X, spot.Y).Center;
        var (run, best) = (0, 0);
        for (var t = Ticks(90); t > 0; t--)
        {
            world.Tick();
            var watched = world.State.Npcs.Any(n => !world.Context.Lookup.Npcs[n.Id].Contact && PerceptionSystem.SightOfPlace(world.Context, n, place) > 0);
            best = Math.Max(best, run = watched ? 0 : run + 1);
        }

        return best * world.TickSeconds;
    }

    [Theory]
    [MemberData(nameof(AllLayers))]
    public void EveryUniform_HasMomentsWhenNobodyWatchesIt(int layer)
    {
        var roles = LayerComposer.Compose(Config, layer).Roles!;
        foreach (var role in roles.Roles)
        foreach (var spot in role.UniformSpots)
        foreach (var seed in Seeds)
            LongestUnwatched(layer, seed, spot).Should().BeGreaterThan(roles.ChangeSeconds + 1, $"{role.Id} at {spot}, seed {seed}: time to change and get out");
    }

    [Fact]
    public void ThePlatformCrowd_WhereTheConductorsUniformHung_WasAlwaysWatched() =>
        LongestUnwatched(2, 7, "platform_crowd").Should().BeLessThan(Config.Roles!.ChangeSeconds);

    // ---- one act counts once

    [Fact]
    public void CuttingTheQueue_CountsOnce_HoweverOftenEIsPressed()
    {
        var (world, events) = TestWorlds.Create(Config, 7);
        var counter = Config.Level.Props.Single(p => p.Id == "counter");
        Put(world, ObjectiveValidation.Create(Config).ReachableTilesWithin(counter.X, counter.Y, 1.2f).First());
        for (var i = 0; i < 4; i++) { world.Enqueue(new InteractCommand()); world.Run(5); }

        events.OfType<AnomalyCommitted>().Count(a => a.Anomaly.ActionType == ActionTypes.CutQueue).Should().Be(1);
    }

    [Fact]
    public void AUniformOutOfPlace_CountsOncePerZone_AndAgainInTheNextLayer()
    {
        var (world, events) = TestWorlds.Create(Config, 7);
        world.State.Player.RoleId = "waiter";
        var (street, station) = (TileIn("street"), TileIn("station"));
        int Noted(string zone) => events.OfType<AnomalyCommitted>().Count(a => a.Anomaly.ActionType == ActionTypes.OutOfRoleZone && a.Anomaly.ZoneId == zone);
        void Cross() { foreach (var tile in new[] { street, station, street, station }) { world.State.Player.Position = tile.Center; world.Tick(); } }

        Cross();
        (Noted("street"), Noted("station")).Should().Be((1, 1));

        world.State.Layer.StartTick = world.State.Tick; // a new stay
        Cross();
        (Noted("street"), Noted("station")).Should().Be((2, 2));
    }

    [Fact]
    public void HidePressedTwice_StaysHidden_ButLeavesAfterHalfASecond()
    {
        var (world, _) = TestWorlds.Create(Config, 7);
        Put(world, new GridPos(24, 15));
        world.Enqueue(new HideCommand());
        world.Tick();
        world.State.Player.Hidden.Should().BeTrue();

        world.Enqueue(new HideCommand());
        world.Run(3);
        world.State.Player.Hidden.Should().BeTrue("the second press came in panic");

        world.Run(Ticks(Config.Balance.Hiding.StaySeconds));
        world.Enqueue(new HideCommand());
        world.Tick();
        world.State.Player.Hidden.Should().BeFalse();
    }

    [Fact]
    public void HideTooFarAway_NamesTheNearestHidingPlace()
    {
        var (world, events) = TestWorlds.Create(Config, 7);
        Put(world, new GridPos(20, 15));
        world.Enqueue(new HideCommand());
        world.Tick();

        events.OfType<HideRefused>().Should().ContainSingle().Which.NearestSpotId.Should().Be("phone_booth");
    }

    [Fact]
    public void Playtest4_StillReplaysExactly_UnderItsOwnData()
    {
        var path = RepoPaths.File("playtests", "2026-12-22b", "run-2026-12-22_02-05-20.json");
        var recording = RunRecording.Load(path);
        var world = ReplayRunner.CreateWorld(RecordedData.Find(path, recording, Config)!, recording);
        var replay = new ReplayRunner(world, recording);
        while (!replay.Finished) { replay.BeforeTick(); world.Tick(); }

        replay.Verify().Should().BeEmpty();
    }
}
