using Wdid.Core.Commands;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

public sealed class SuspicionSystemTests
{
    [Fact]
    public void ContextMatters_RunningIsStrangeInTheCafe_ButNormalWhenCatchingTheTrain()
    {
        static List<AnomalyCommitted> RunInCafe(int stepIndex)
        {
            var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig);
            world.State.Mission.StepIndex = stepIndex;
            world.State.Player.Position = new Vec2(10.5f, 11.5f);
            world.Enqueue(new RunCommand(true));
            world.Enqueue(new MoveCommand(new Vec2(1, 0)));
            world.Run(20);
            return events.OfType<AnomalyCommitted>().Where(a => a.Anomaly.NormId == "pace").ToList();
        }

        RunInCafe(0).Should().NotBeEmpty("step 1: running through a quiet café is out of the ordinary");
        RunInCafe(3).Should().BeEmpty("step 4: catching the train makes running normal");
    }

    private static readonly string[] TwoRooms =
    {
        "###########",
        "#....#....#",
        "#....#....#",
        "#....#....#",
        "###########",
    };

    private static (World World, List<IWorldEvent> Events) WatcherBehindWall(float alertness = 1f)
    {
        var watcher = TestWorlds.Npc("watcher", 7, 2, alertness);
        var items = new[] { new Wdid.Core.Config.ItemConfig { Id = "gem", Name = "gem", X = 3, Y = 2, TheftScore = 1.0 } };
        var props = new[] { new Wdid.Core.Config.PropConfig { Id = "lamp", Kind = "lamp", X = 3, Y = 1, Bendable = true } };
        var result = TestWorlds.Create(TestWorlds.Custom(TwoRooms, 2, 2, npcs: new[] { watcher }, items: items, props: props));
        result.World.State.Npcs[0].Facing = new Vec2(-1, 0); // looking straight at the wall (and the player behind it)
        return result;
    }

    [Fact]
    public void SilentAnomalyBehindAWall_RaisesNoSuspicion()
    {
        var (world, events) = WatcherBehindWall();
        world.Enqueue(new TakeItemCommand());

        world.Run(5);

        events.OfType<AnomalyCommitted>().Should().ContainSingle("taking the gem is theft");
        events.OfType<AnomalyNoticed>().Should().BeEmpty();
        world.State.Npcs[0].Suspicion.Should().Be(0);
    }

    [Fact]
    public void LoudAnomalyBehindAWall_IsHeard()
    {
        var (world, events) = WatcherBehindWall();
        world.Enqueue(new BendCommand());

        world.Run(2);

        events.OfType<AnomalyNoticed>().Should().ContainSingle().Which.Heard.Should().BeTrue();
        world.State.Npcs[0].Suspicion.Should().BeGreaterThan(0);
    }

    [Fact]
    public void SameAnomalyInPlainSight_IsSeen_AndScalesWithAlertness()
    {
        var rows = new[] { "#########", "#.......#", "#########" };
        var items = new[] { new Wdid.Core.Config.ItemConfig { Id = "gem", Name = "gem", X = 2, Y = 1, TheftScore = 1.0 } };
        float SuspicionFor(float alertness)
        {
            // Shock off: this is about the plain gain (a theft this blatant would otherwise lift both to the shock floor).
            var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 1, 1, npcs: new[] { TestWorlds.Npc("w", 5, 1, alertness) }, items: items,
                balance: b => b with { Suspicion = b.Suspicion with { ShockSuspicion = 0, AlertRadius = 0 } }));
            world.State.Npcs[0].Facing = new Vec2(-1, 0);
            world.Enqueue(new TakeItemCommand());
            world.Run(2);
            return world.State.Npcs[0].Suspicion;
        }

        var alert = SuspicionFor(1f);
        var dreamy = SuspicionFor(0.25f);

        alert.Should().BeGreaterThan(0);
        dreamy.Should().BeApproximately(alert * 0.25f, 1e-4f);
    }

    [Fact]
    public void HiddenPlayer_IsNotSeen()
    {
        var rows = new[] { "#########", "#.......#", "#########" };
        var (world, events) = TestWorlds.Create(TestWorlds.Custom(rows, 2, 1, npcs: new[] { TestWorlds.Npc("w", 5, 1) }));
        world.State.Npcs[0].Facing = new Vec2(-1, 0);
        world.State.Player.Hidden = true;
        world.Enqueue(new RunCommand(true));

        world.Run(20);

        world.State.Npcs[0].SeesPlayer.Should().BeFalse();
        world.State.Npcs[0].Suspicion.Should().Be(0);
    }

    [Fact]
    public void Suspicion_DecaysOnlyAfterTheQuietDelay()
    {
        var rows = new[] { "#####", "#...#", "#####" };
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 1, 1, npcs: new[] { TestWorlds.Npc("n", 3, 1) }));
        var npc = world.State.Npcs[0];
        npc.Facing = new Vec2(1, 0);
        npc.Suspicion = 0.5f;
        var cfg = world.Config.Balance.Suspicion;

        world.Run((int)(cfg.DecayDelaySeconds / world.TickSeconds) - 2);
        npc.Suspicion.Should().Be(0.5f);

        world.Run((int)(10 / world.TickSeconds));
        npc.Suspicion.Should().BeLessThan(0.5f).And.BeGreaterThan(0.5f - (cfg.DecayPerSecond * 11));
    }

    [Fact]
    public void Gossip_ReachesOnlyNpcsThatCanSeeTheSuspiciousOne()
    {
        var rows = new[]
        {
            "###########",
            "#....#....#",
            "#.........#",
            "#....#....#",
            "###########",
        };
        var npcs = new[]
        {
            TestWorlds.Npc("source", 3, 2),
            TestWorlds.Npc("watching", 1, 2),     // faces the source
            TestWorlds.Npc("facing_away", 3, 3),  // right next to it, looking away
            TestWorlds.Npc("behind_wall", 6, 1),  // in range, but the wall (5,1) blocks the view
        };
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 9, 3, npcs: npcs));
        var s = world.State.Npcs;
        s[0].Suspicion = 0.9f;
        s[0].Facing = new Vec2(0, -1);
        s[1].Facing = new Vec2(1, 0);
        s[2].Facing = new Vec2(0, 1);
        s[3].Facing = new Vec2(-1, 0.3f);

        world.Run(40);

        s[1].Suspicion.Should().BeGreaterThan(0.1f);
        s[2].Suspicion.Should().Be(0);
        s[3].Suspicion.Should().Be(0);
        s[1].Suspicion.Should().BeLessThan(s[0].Suspicion, "gossip never makes anyone more suspicious than its source");
    }

    [Fact]
    public void Tension_GrowsWithSuspicion()
    {
        var (world, _) = TestWorlds.Create(TestWorlds.DefaultConfig);
        world.Tick();
        world.State.Dream.Tension.Should().Be(0);

        foreach (var n in world.State.Npcs.Take(5)) n.Suspicion = 0.6f;
        world.Tick();

        var t = world.Config.Balance.Tension;
        var nonContact = world.State.Everyone.Count() - 1; // the ones riding the train still belong to the town
        world.State.Dream.Tension.Should().BeApproximately((5 * 0.6f / nonContact * t.AverageSuspicionWeight) + (0.6f * t.MaxSuspicionWeight), 0.5f);
    }

    [Fact]
    public void ContactNpc_NeverGetsSuspicious()
    {
        var (world, _) = TestWorlds.Create(TestWorlds.DefaultConfig);
        world.State.Mission.TrainPresent = true; // the contact comes with the train
        world.Tick();
        var contact = world.State.Npcs.Single(n => n.Id == "grey_coat");
        world.State.Player.Position = contact.Position + new Vec2(0, 1);
        contact.Facing = new Vec2(0, 1);
        world.Enqueue(new BendCommand());

        world.Run(5);

        contact.Suspicion.Should().Be(0);
    }

    private static Wdid.Core.Judging.Anomaly Act(string action, long tick) =>
        new(tick, tick, "conformity", action, 0.5, 0, "test", "test", new Vec2(2.5f, 1.5f), "room");

    [Fact]
    public void RepeatedDistinctActs_SeenByTheSameNpc_RaiseSuspicionFaster()
    {
        var rows = new[] { "#########", "#.......#", "#########" };
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 2, 1, npcs: new[] { TestWorlds.Npc("w", 5, 1) }));
        var npc = world.State.Npcs[0];
        npc.Facing = new Vec2(-1, 0);
        world.Tick();
        var gains = new List<float>();
        for (var i = 0; i < 3; i++)
        {
            var before = npc.Suspicion;
            world.Context.Frame.SightOfPlayer[npc.Id] = 1f;
            Wdid.Core.Systems.SuspicionSystem.Perceive(world.Context, Act(i % 2 == 0 ? "jump" : "bend", 100 + (i * 100)));
            gains.Add(npc.Suspicion - before);
        }

        gains[1].Should().BeGreaterThan(gains[0] * 1.2f);
        gains[2].Should().BeGreaterThan(gains[1]);
    }

    [Fact]
    public void SamplesOfOneContinuousAct_DoNotCompound()
    {
        var rows = new[] { "#########", "#.......#", "#########" };
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 2, 1, npcs: new[] { TestWorlds.Npc("w", 5, 1) }));
        var npc = world.State.Npcs[0];
        world.Tick();
        world.Context.Frame.SightOfPlayer[npc.Id] = 1f;
        var sample = world.Context.SampleTicks;

        Wdid.Core.Systems.SuspicionSystem.Perceive(world.Context, Act("run", world.Context.Tick));
        var wariness = npc.Wariness;
        for (var i = 0; i < 3; i++)
        {
            world.State.Tick += sample;
            Wdid.Core.Systems.SuspicionSystem.Perceive(world.Context, Act("run", world.Context.Tick));
        }

        npc.Wariness.Should().BeApproximately(wariness, 0.001f, "running for two seconds is one strange act, not four");
    }

    [Fact]
    public void BusyZones_WidenVision()
    {
        var (world, _) = TestWorlds.Create(TestWorlds.DefaultConfig);
        var p = world.Config.Balance.Perception;

        var street = Wdid.Core.Systems.PerceptionSystem.Vision(world.Context, new Vec2(10.5f, 15.5f));
        var cafe = Wdid.Core.Systems.PerceptionSystem.Vision(world.Context, new Vec2(10.5f, 11.5f));

        street.Should().Be((p.VisionRange, p.VisionHalfAngleDegrees));
        cafe.Range.Should().BeGreaterThan(p.VisionRange);
        cafe.HalfAngle.Should().BeGreaterThan(p.VisionHalfAngleDegrees);
    }
}
