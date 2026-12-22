using Wdid.Core.Geometry;
using Wdid.Core.Map;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Map;

public sealed class VisionConeBuilderTests
{
    private const float BoundaryMargin = 0.01f;

    private static bool InFan(Vec2 eye, List<Vec2> rim, Vec2 p)
    {
        // Ray-casting point-in-polygon over [eye, rim...].
        var inside = false;
        var count = rim.Count + 1;
        Vec2 At(int i) => i == 0 ? eye : rim[i - 1];
        for (int i = 0, j = count - 1; i < count; j = i++)
        {
            var a = At(i);
            var b = At(j);
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < ((b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y)) + a.X) inside = !inside;
        }

        return inside;
    }

    private static float DistanceToFanBoundary(Vec2 eye, List<Vec2> rim, Vec2 p)
    {
        static float Seg(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a;
            var t = ab.LengthSquared < 1e-12f ? 0 : Math.Clamp(Vec2.Dot(p - a, ab) / ab.LengthSquared, 0, 1);
            return Vec2.Distance(p, a + (ab * t));
        }

        var best = Seg(p, eye, rim[0]);
        best = MathF.Min(best, Seg(p, eye, rim[^1]));
        for (var i = 1; i < rim.Count; i++) best = MathF.Min(best, Seg(p, rim[i - 1], rim[i]));
        return best;
    }

    [Fact]
    public void DrawnCone_MatchesPerceptionEverywhereAwayFromItsEdge()
    {
        var config = TestWorlds.DefaultConfig;
        var map = new WorldMap(config.Level);
        var sight = new LineOfSight(map);
        var builder = new VisionConeBuilder(map, sight);
        var p = config.Balance.Perception;
        var rng = new System.Random(5);
        var rim = new List<Vec2>();
        var checkedPoints = 0;
        var arcBand = p.VisionRange * MathF.Cos(VisionConeBuilder.ArcStepDegrees * MathF.PI / 180f);

        foreach (var npc in config.Level.Npcs)
        for (var f = 0; f < 8; f++)
        {
            var eye = new GridPos(npc.X, npc.Y).Center + new Vec2((float)rng.NextDouble() * 0.6f - 0.3f, (float)rng.NextDouble() * 0.6f - 0.3f);
            var facing = Vec2.FromAngle((float)(rng.NextDouble() * Math.PI * 2));
            builder.Build(eye, facing, p.VisionRange, p.VisionHalfAngleDegrees, rim);
            for (var k = 0; k < 300; k++)
            {
                var target = eye + new Vec2((float)(rng.NextDouble() * 2 - 1) * p.VisionRange, (float)(rng.NextDouble() * 2 - 1) * p.VisionRange);
                var d = Vec2.Distance(eye, target);
                if (d < 0.05f || d > arcBand && d < p.VisionRange + 0.05f) continue; // the arc is drawn as chords
                if (DistanceToFanBoundary(eye, rim, target) < BoundaryMargin) continue;
                var seen = sight.CanSee(eye, facing, target, p.VisionRange, p.VisionHalfAngleDegrees);
                InFan(eye, rim, target).Should().Be(seen, $"eye {eye} facing {facing} target {target} ({npc.Id})");
                checkedPoints++;
            }
        }

        checkedPoints.Should().BeGreaterThan(20_000);
    }

    [Fact]
    public void ConeIsClippedByWalls()
    {
        var config = TestWorlds.Custom(new[] { "#########", "#...#...#", "#...#...#", "#########" }, 1, 1);
        var map = new WorldMap(config.Level);
        var builder = new VisionConeBuilder(map, new LineOfSight(map));
        var rim = new List<Vec2>();

        builder.Build(new Vec2(2.5f, 1.5f), new Vec2(1, 0), 7, 60, rim);

        rim.Should().OnlyContain(v => v.X <= 4.0001f, "the wall at x = 4 stops every ray");
        rim.Max(v => v.X).Should().BeApproximately(4f, 1e-3f);
    }

    [Fact]
    public void Build_DoesNotAllocateAfterWarmUp()
    {
        var config = TestWorlds.DefaultConfig;
        var map = new WorldMap(config.Level);
        var builder = new VisionConeBuilder(map, new LineOfSight(map));
        var rim = new List<Vec2>();
        var eye = new GridPos(9, 10).Center;
        for (var i = 0; i < 20; i++) builder.Build(eye, Vec2.FromAngle(i), 7, 60, rim);

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 200; i++) builder.Build(eye, Vec2.FromAngle(i * 0.37f), 7, 60, rim);
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;

        allocated.Should().BeLessThan(1024);
    }

    [Fact]
    public void ConeFromTheEyeTheSimulationUsed_AgreesWithSeesPlayer_DuringARun()
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig, 7);
        var runner = new ScriptRunner(world, CommandScript.Load(RepoPaths.File("scripts", "chaotic.json")));
        var builder = new VisionConeBuilder(world.Map, world.Context.Sight);
        var p = world.Config.Balance.Perception;
        var rim = new List<Vec2>();
        var compared = 0;
        var seenCount = 0;
        while (!runner.Finished && !world.State.Mission.Completed)
        {
            runner.BeforeTick();
            var hiddenDuringPerception = world.State.Player.Hidden; // hiding changes after perception within a tick
            var dark = world.State.Dream.BlackoutRemaining > 0; // nobody looks in the dark after a collapse
            world.Tick();
            if (dark) continue;
            if (hiddenDuringPerception || world.State.Player.Hidden) continue;
            if (world.LastTickEvents.Any(e => e is Wdid.Core.Events.DreamCollapsed)) continue; // respawned after perception
            var target = world.State.Player.Position;
            foreach (var npc in world.State.Npcs)
            {
                builder.Build(npc.EyePosition, npc.EyeFacing, npc.EyeRange, npc.EyeHalfAngle, rim);
                if (rim.Count == 0) continue;
                var d = Vec2.Distance(npc.EyePosition, target);
                if (d > npc.EyeRange * 0.99f || d < 0.05f || DistanceToFanBoundary(npc.EyePosition, rim, target) < BoundaryMargin) continue;
                InFan(npc.EyePosition, rim, target).Should().Be(npc.SeesPlayer, $"{npc.Id} at tick {world.State.Tick}");
                compared++;
                if (npc.SeesPlayer) seenCount++;
            }
        }

        runner.ShouldHaveNoRequiredTimeouts();
        compared.Should().BeGreaterThan(3_000);
        seenCount.Should().BeGreaterThan(100);
    }
}
