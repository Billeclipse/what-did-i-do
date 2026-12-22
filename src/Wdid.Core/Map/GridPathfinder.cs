using Wdid.Core.Geometry;

namespace Wdid.Core.Map;

/// <summary>
/// A* over the tile grid (8 directions, no corner cutting, deterministic tie-breaking).
/// Passability is a callback so staff, customers and the player's autopilot can share one implementation.
/// </summary>
public sealed class GridPathfinder
{
    private const float Diagonal = 1.41421356f;
    private static readonly GridPos[] Directions =
    {
        new(1, 0), new(-1, 0), new(0, 1), new(0, -1), new(1, 1), new(1, -1), new(-1, 1), new(-1, -1),
    };

    private readonly WorldMap _map;

    public GridPathfinder(WorldMap map) => _map = map;

    /// <summary>
    /// Returns the tiles to walk through from <paramref name="start"/> (excluded) to <paramref name="goal"/> (included),
    /// an empty list if already there, or null if unreachable within <paramref name="maxExpanded"/> nodes.
    /// </summary>
    public IReadOnlyList<GridPos>? FindPath(GridPos start, GridPos goal, Func<GridPos, bool> passable, int maxExpanded = 5000)
    {
        if (start == goal) return Array.Empty<GridPos>();
        if (!_map.InBounds(goal) || !passable(goal)) return null;

        var w = _map.Width;
        var size = w * _map.Height;
        var g = new float[size];
        Array.Fill(g, float.PositiveInfinity);
        var cameFrom = new int[size];
        Array.Fill(cameFrom, -1);
        var closed = new bool[size];
        var open = new PriorityQueue<int, (float F, float H, int Order)>();
        var order = 0;

        int Index(GridPos p) => (p.Y * w) + p.X;
        GridPos At(int i) => new(i % w, i / w);

        var startIndex = Index(start);
        var goalIndex = Index(goal);
        g[startIndex] = 0;
        open.Enqueue(startIndex, (Heuristic(start, goal), Heuristic(start, goal), order++));
        var expanded = 0;

        while (open.TryDequeue(out var current, out _))
        {
            if (closed[current]) continue;
            if (current == goalIndex) return Reconstruct(cameFrom, current, startIndex, At);
            closed[current] = true;
            if (++expanded > maxExpanded) return null;

            var cp = At(current);
            foreach (var d in Directions)
            {
                var np = cp + d;
                if (!_map.InBounds(np) || !passable(np)) continue;
                var diagonal = d.X != 0 && d.Y != 0;
                if (diagonal && (!passable(new GridPos(cp.X + d.X, cp.Y)) || !passable(new GridPos(cp.X, cp.Y + d.Y)))) continue;
                var ni = Index(np);
                if (closed[ni]) continue;
                var tentative = g[current] + (diagonal ? Diagonal : 1f);
                if (tentative >= g[ni]) continue;
                g[ni] = tentative;
                cameFrom[ni] = current;
                var h = Heuristic(np, goal);
                open.Enqueue(ni, (tentative + h, h, order++));
            }
        }

        return null;
    }

    private static float Heuristic(GridPos a, GridPos b)
    {
        var dx = Math.Abs(a.X - b.X);
        var dy = Math.Abs(a.Y - b.Y);
        return Math.Max(dx, dy) + ((Diagonal - 1f) * Math.Min(dx, dy));
    }

    private static IReadOnlyList<GridPos> Reconstruct(int[] cameFrom, int current, int start, Func<int, GridPos> at)
    {
        var path = new List<GridPos>();
        while (current != start && current >= 0)
        {
            path.Add(at(current));
            current = cameFrom[current];
        }

        path.Reverse();
        return path;
    }
}
