using Wdid.Core.Geometry;
using Wdid.Core.Map;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Map;

public sealed class GridPathfinderTests
{
    private static (GridPathfinder Paths, WorldMap Map) Build(params string[] rows)
    {
        var map = new WorldMap(TestWorlds.Custom(rows, 1, 1).Level);
        return (new GridPathfinder(map), map);
    }

    [Fact]
    public void FindsPathAroundWall()
    {
        var (paths, map) = Build(
            "#######",
            "#..#..#",
            "#..#..#",
            "#.....#",
            "#######");

        var path = paths.FindPath(new GridPos(1, 1), new GridPos(5, 1), map.IsWalkable);

        path.Should().NotBeNull();
        path![^1].Should().Be(new GridPos(5, 1));
        path.Should().OnlyContain(p => map.IsWalkable(p));
        path.Should().Contain(p => p.Y == 3, "the only way round the wall is through row 3");
    }

    [Fact]
    public void NeverCutsCorners()
    {
        var (paths, map) = Build(
            "#####",
            "#.#.#",
            "#...#",
            "#####");

        var path = paths.FindPath(new GridPos(1, 1), new GridPos(3, 1), map.IsWalkable)!;

        var full = new[] { new GridPos(1, 1) }.Concat(path).ToList();
        for (var i = 1; i < full.Count; i++)
        {
            var a = full[i - 1];
            var b = full[i];
            if (a.X != b.X && a.Y != b.Y)
            {
                map.IsWalkable(new GridPos(b.X, a.Y)).Should().BeTrue();
                map.IsWalkable(new GridPos(a.X, b.Y)).Should().BeTrue();
            }
        }
    }

    [Fact]
    public void UnreachableGoal_ReturnsNull()
    {
        var (paths, map) = Build(
            "#####",
            "#.#.#",
            "#####");

        paths.FindPath(new GridPos(1, 1), new GridPos(3, 1), map.IsWalkable).Should().BeNull();
        paths.FindPath(new GridPos(1, 1), new GridPos(2, 1), map.IsWalkable).Should().BeNull("the goal is a wall");
    }

    [Fact]
    public void StartEqualsGoal_IsEmptyPath()
    {
        var (paths, map) = Build("###", "#.#", "###");

        paths.FindPath(new GridPos(1, 1), new GridPos(1, 1), map.IsWalkable).Should().BeEmpty();
    }

    [Fact]
    public void IsDeterministic()
    {
        var (paths, map) = Build(
            "########",
            "#......#",
            "#......#",
            "#......#",
            "########");

        var a = paths.FindPath(new GridPos(1, 1), new GridPos(6, 3), map.IsWalkable)!;
        var b = paths.FindPath(new GridPos(1, 1), new GridPos(6, 3), map.IsWalkable)!;

        a.Should().Equal(b);
        a.Count.Should().Be(5, "octile distance of (5,2) is 5 moves");
    }

    [Fact]
    public void DefaultLevel_EveryRoutineIsReachable()
    {
        var config = TestWorlds.DefaultConfig;
        var map = new WorldMap(config.Level);
        var paths = new GridPathfinder(map);

        foreach (var npc in config.Level.Npcs)
        {
            var from = new GridPos(npc.X, npc.Y);
            foreach (var stop in npc.Routine)
                paths.FindPath(from, new GridPos(stop.X, stop.Y), map.IsWalkable).Should().NotBeNull($"{npc.Id} must reach ({stop.X},{stop.Y})");
        }
    }
}
