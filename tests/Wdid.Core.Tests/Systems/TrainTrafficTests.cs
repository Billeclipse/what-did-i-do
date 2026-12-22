using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Recording;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

/// <summary>
/// Milestone V1: the train rolls in, stands and leaves. Its passengers come and go with it, nobody is ever driven over,
/// and it can be boarded exactly when it could be before.
/// </summary>
public sealed class TrainTrafficTests
{
    private static readonly GameConfig Config = TestWorlds.DefaultConfig;
    private static readonly TrainConfig Train = Config.Mission.Train!;
    private static readonly string[] Riders = { "passenger_1", "passenger_2", "grey_coat" };

    private static int Ticks(double seconds) => (int)Math.Round(seconds / Config.Balance.Simulation.TickSeconds);

    private static TrainPhase Phase(World world) => TrainTraffic.Of(world.Config.Mission.Train, world.State.Mission).Phase;

    /// <summary>A world waiting for the train at catch_train: it stands when <paramref name="seconds"/> have passed.</summary>
    private static (World World, List<IWorldEvent> Events) TrainIn(double seconds)
    {
        var (world, events) = TestWorlds.Create(Config, 7);
        var m = world.State.Mission;
        m.StepIndex = Config.Mission.Steps.ToList().FindIndex(s => s.Id == "catch_train");
        world.State.Player.Inventory.Add("briefcase");
        (m.TrainWaitSeconds, m.TrainNextSeconds, m.TrainTimer, m.TrainPresent, m.TrainsMissed) = (30, 20, (float)seconds, false, 1);
        return (world, events);
    }

    private static void Put(World world, float x, float y)
    {
        world.State.Player.Position = new Vec2(x, y);
        world.State.Player.ZoneId = world.Map.TileAt(GridPos.FromWorld(new Vec2(x, y))).ZoneId;
    }

    private static bool OnTheRails(World world, Vec2 at) => world.Map.TileAt(GridPos.FromWorld(at)).ZoneId == Train.Zone;

    [Fact]
    public void TheFirstTrain_RollsInFromTheEvent_LaterOnesAreInWhenTheClockSaysSo()
    {
        var m = new MissionState { TrainPresent = true, TrainWaitSeconds = 30, TrainNextSeconds = 20, TrainTimer = 30 };
        TrainPhase At(float timer) { m.TrainTimer = timer; return TrainTraffic.Of(Train, m).Phase; }

        At(30).Should().Be(TrainPhase.Arriving);
        At(30 - Train.ArriveSeconds - 0.01f).Should().Be(TrainPhase.Standing);
        At(0.01f).Should().Be(TrainPhase.Standing);

        (m.TrainPresent, m.TrainsMissed) = (false, 1);
        At(20).Should().Be(TrainPhase.Leaving);
        At(20 - Train.LeaveSeconds - 0.01f).Should().Be(TrainPhase.Away);
        At(Train.ArriveSeconds).Should().Be(TrainPhase.Arriving);

        m.TrainPresent = true;
        At(30).Should().Be(TrainPhase.Standing, "it has already rolled in before the clock ran out");
        At(-1).Should().Be(TrainPhase.Standing);
        TrainTraffic.Of(null, new MissionState { TrainPresent = true, TrainWaitSeconds = 30, TrainTimer = 30 }).Phase.Should().Be(TrainPhase.Standing, "without the rule it is simply there");
    }

    [Fact]
    public void OneArrivalAndDeparture_RaisesItsEventsInOrder_AndBringsAndTakesItsPassengers()
    {
        var (world, events) = TrainIn(4);
        world.State.Npcs.Select(n => n.Id).Should().NotContain(Riders);
        world.State.Everyone.Should().HaveCount(Config.Level.Npcs.Count);

        while (!world.State.Mission.TrainPresent)
        {
            world.State.Npcs.Select(n => n.Id).Should().NotContain(Riders, "they are still on it");
            world.Tick();
        }

        world.State.Npcs.Select(n => n.Id).Should().Equal(Config.Level.Npcs.Select(n => n.Id), "back in the level's order");
        world.State.Riding.Should().BeNull();
        world.Run(Ticks(31));

        world.State.Npcs.Select(n => n.Id).Should().NotContain(Riders);
        events.Where(e => e is TrainArriving or TrainDoorsMoved or TrainArrived or TrainDeparted).Select(e => e is TrainDoorsMoved d ? $"doors {d.Open}" : e.GetType().Name)
            .Should().Equal("TrainArriving", "doors True", "TrainArrived", "TrainDeparted", "doors False");
        var arriving = events.OfType<TrainArriving>().Single().Tick;
        (events.OfType<TrainArrived>().Single().Tick - arriving).Should().BeCloseTo(Ticks(Train.ArriveSeconds), 1);
    }

    [Fact]
    public void WhileAway_ThePassengersSeeNothing_AndBlockNobody()
    {
        var (world, events) = TrainIn(15);
        Put(world, 34.5f, 1.5f); // exactly where passenger_1 sits when the train is in
        world.Enqueue(new BendCommand());
        world.Run(Ticks(3));

        world.State.Player.Position.Should().Be(new Vec2(34.5f, 1.5f), "nobody is there to push the player away");
        world.State.Everyone.Where(n => Riders.Contains(n.Id)).Should().OnlyContain(n => !n.SeesPlayer && n.Suspicion == 0);
        events.OfType<AnomalyNoticed>().Should().NotContain(e => Riders.Contains(e.NpcId));
    }

    [Fact]
    public void APlayerOnTheRails_IsSetDownOnThePlatform_BeforeTheTrainRollsIn()
    {
        var (world, events) = TrainIn(4);
        Put(world, 34.5f, 1.5f);

        while (!world.State.Mission.TrainPresent)
        {
            world.Enqueue(new MoveCommand(new Vec2(0, -1))); // keeps walking at it
            world.Tick();
            if (Phase(world) == TrainPhase.Arriving) OnTheRails(world, world.State.Player.Position).Should().BeFalse();
        }

        var down = events.OfType<SetDown>().Should().ContainSingle().Subject;
        down.ActorId.Should().Be(ActorIds.Player);
        world.Map.TileAt(GridPos.FromWorld(down.To)).ZoneId.Should().Be(Train.PlatformZone);
        events.OfType<DreamCollapsed>().Should().BeEmpty();
        world.Run(Ticks(1));
        world.Context.CurrentStep.Id.Should().Be("hand_over", "whoever pushed against the doors walks in as soon as it stands");
    }

    [Fact]
    public void APlayerInADepartingTrain_IsSetDown_AndCanTakeTheNext()
    {
        var (world, events) = TrainIn(0.1);
        world.Run(Ticks(0.2));
        Put(world, 40.5f, 1.5f);
        world.Tick();
        world.Context.CurrentStep.Id.Should().Be("hand_over");
        world.State.Mission.TrainTimer = 0.05f;
        world.Run(3);

        Phase(world).Should().Be(TrainPhase.Leaving);
        events.OfType<SetDown>().Should().ContainSingle();
        OnTheRails(world, world.State.Player.Position).Should().BeFalse();

        world.Run(Ticks(20));
        Phase(world).Should().Be(TrainPhase.Standing);
        world.Enqueue(new MoveToCommand(31, 2, false));
        world.Run(Ticks(8));
        world.Enqueue(new InteractCommand());
        world.Run(2);
        world.State.Mission.Completed.Should().BeTrue("the contact came back with the next train");
    }

    [Fact]
    public void AProjectionOnTheRails_IsSetDownToo_AndOneOffTheTrainStaysBehind()
    {
        var (world, events) = TrainIn(0.1);
        world.Run(Ticks(0.2));
        var left = world.State.Npcs.Single(n => n.Id == "passenger_1");
        left.Position = new Vec2(36.5f, 4.5f);
        var chaser = world.State.Npcs.Single(n => n.Id == "gate_guard");
        chaser.Position = new Vec2(43.5f, 1.5f);
        world.State.Mission.TrainTimer = 0.05f;
        world.Run(3);

        events.OfType<SetDown>().Should().ContainSingle().Which.ActorId.Should().Be("gate_guard");
        world.State.Npcs.Should().Contain(left).And.Contain(chaser);
        world.State.Riding!.Select(n => n.Id).Should().BeEquivalentTo("passenger_2", "grey_coat");
        world.Run(Ticks(15));
        OnTheRails(world, left.Position).Should().BeFalse("it waits on the platform, not on the rails");
        world.Run(Ticks(20));
        world.State.Npcs.Select(n => n.Id).Should().Equal(Config.Level.Npcs.Select(n => n.Id));
    }

    [Fact]
    public void NobodyIsEverOnTheRails_WhileTheTrainMoves_AndBodiesNeverOverlap()
    {
        foreach (var seed in new ulong[] { 1, 2, 3 })
        {
            var (world, _) = TestWorlds.Create(Config, seed);
            world.State.Mission.StepIndex = 3;
            (world.State.Mission.TrainWaitSeconds, world.State.Mission.TrainNextSeconds, world.State.Mission.TrainTimer) = (6, 6, 1);
            Put(world, 35.5f, 3.5f);
            for (var i = 0; i < Ticks(60); i++)
            {
                if (i % 40 == 0) world.Enqueue(new MoveCommand(new Vec2((i / 40 % 3) - 1, (i / 80 % 2 * 2) - 1)));
                foreach (var n in world.State.Npcs.Where(n => n.Id is "gate_guard" or "commuter_1" or "passenger_2")) n.Suspicion = 0.95f;
                world.State.Dream.AttackPressure = 0;
                world.Tick();
                if (Phase(world) is not (TrainPhase.Arriving or TrainPhase.Leaving)) continue;
                OnTheRails(world, world.State.Player.Position).Should().BeFalse();
                world.State.Npcs.Should().NotContain(n => OnTheRails(world, n.Position));
                var bodies = world.State.Npcs.Select(n => n.Position).ToList();
                for (var a = 0; a < bodies.Count; a++)
                for (var b = a + 1; b < bodies.Count; b++)
                    Vec2.Distance(bodies[a], bodies[b]).Should().BeGreaterThan(Config.Balance.Collision.NpcRadius * 2 - 0.02f);
            }
        }
    }

    [Fact]
    public void NobodyCanReachTheFirstTrain_BeforeItStands()
    {
        // The step that announces it starts where the briefcase is taken: run for it at once, with a full breath.
        var (world, events) = TestWorlds.Create(Config, 7);
        world.State.Mission.StepIndex = Config.Mission.Steps.ToList().FindIndex(s => s.Id == "leave_quietly");
        world.State.Player.Inventory.Add("briefcase");
        var schedule = Config.Mission.Steps.Single(s => s.StartTrain is not null).StartTrain!;
        MissionSystem.StartTrain(world.State.Mission, schedule.WaitSeconds, schedule.NextTrainSeconds, 0, null);
        Put(world, 17.5f, 2.5f);
        world.Enqueue(new MoveToCommand(31, 2, true));
        while (Phase(world) == TrainPhase.Arriving) world.Tick();

        world.TimeSeconds.Should().BeApproximately(Train.ArriveSeconds, 0.1);
        world.Map.TileAt(GridPos.FromWorld(world.State.Player.Position)).ZoneId.Should().NotBe(Train.PlatformZone, "they are not even in the station yet");
        events.OfType<SetDown>().Should().BeEmpty();
    }

    [Fact]
    public void ATownOnTheTrain_SurvivesSaving()
    {
        var (world, _) = TrainIn(4);
        world.Run(10);
        var json = WorldStateSerializer.Serialize(world.State);

        var loaded = WorldStateSerializer.Deserialize(json);

        json.Should().Contain("riding");
        loaded.Riding!.Select(n => n.Id).Should().BeEquivalentTo(Riders);
        WorldStateSerializer.Serialize(loaded).Should().Be(json);
    }

    [Fact]
    public void WithoutTheRule_EverybodyStandsWhereTheyAlwaysDid()
    {
        var (world, events) = TestWorlds.Create(Config with { Mission = Config.Mission with { Train = null } }, 7);
        world.Run(200);

        world.State.Npcs.Should().HaveCount(Config.Level.Npcs.Count);
        world.State.Riding.Should().BeNull();
        WorldStateSerializer.Serialize(world.State).Should().NotContain("riding");
        events.Should().NotContain(e => e is TrainArriving || e is TrainDoorsMoved || e is SetDown);
    }

    [Fact]
    public void Playtest5_IsAFullWin_AndStillReplaysExactly_UnderItsOwnData()
    {
        var path = RepoPaths.File("playtests", "2026-12-22c", "run-2026-12-22_02-53-15.json");
        var recording = RunRecording.Load(path);
        var world = ReplayRunner.CreateWorld(RecordedData.Find(path, recording, Config)!, recording);
        var replay = new ReplayRunner(world, recording);
        while (!replay.Finished) { replay.BeforeTick(); world.Tick(); }

        replay.Verify().Should().BeEmpty();
        world.DreamWon.Should().BeTrue("a human got out of the dream");
        world.TimeSeconds.Should().BeApproximately(342, 0.1);
        world.State.Layer.History.Should().NotContain(v => v.KickedOut);
    }
}
