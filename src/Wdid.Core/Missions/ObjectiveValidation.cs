using Wdid.Core.Config;
using Wdid.Core.Geometry;
using Wdid.Core.Map;

namespace Wdid.Core.Missions;

/// <summary>
/// What an objective may ask while validating: the config, which ids exist, and which places the player can actually reach
/// from the start (walking only, same movement rules as the A* planner).
/// </summary>
public sealed class ObjectiveValidation
{
    private readonly bool[] _reachable;
    private readonly int _width;
    private readonly int _height;

    private ObjectiveValidation(GameConfig config, bool[] reachable, int width, int height)
    {
        Config = config;
        _reachable = reachable;
        _width = width;
        _height = height;
    }

    /// <summary>
    /// Works out where the player can walk from the start (8 directions, no corner cutting, like the A* planner), without
    /// entering <paramref name="closedZones"/> if any are given.
    /// </summary>
    public static ObjectiveValidation Create(GameConfig config, IReadOnlyList<string>? closedZones = null)
    {
        var level = config.Level;
        var map = new WorldMap(level);
        bool Open(GridPos p) => map.IsWalkable(p) && (closedZones is null || map.TileAt(p).ZoneId is not { } zone || !closedZones.Contains(zone));
        var reachable = new bool[map.Width * map.Height];
        var queue = new Queue<GridPos>();
        var start = new GridPos(level.PlayerStartX, level.PlayerStartY);
        reachable[(start.Y * map.Width) + start.X] = true;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var p = queue.Dequeue();
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                var n = new GridPos(p.X + dx, p.Y + dy);
                if (!Open(n) || reachable[(n.Y * map.Width) + n.X]) continue;
                if (dx != 0 && dy != 0 && (!Open(new GridPos(p.X + dx, p.Y)) || !Open(new GridPos(p.X, p.Y + dy)))) continue;
                reachable[(n.Y * map.Width) + n.X] = true;
                queue.Enqueue(n);
            }
        }

        return new ObjectiveValidation(config, reachable, map.Width, map.Height);
    }

    public GameConfig Config { get; }

    /// <summary>Id of the step being validated (for messages).</summary>
    public string StepId { get; set; } = "";

    public string Error(string message) => $"mission: step '{StepId}' {message}";

    /// <summary>True for level items and for items handed out by props (e.g. the coffee from the counter).</summary>
    public bool ItemExists(string id) =>
        Config.Level.Items.Any(i => i.Id == id) || Config.Level.Props.Any(p => p.GivesItem == id);

    public NpcConfig? Npc(string id) => Config.Level.Npcs.FirstOrDefault(n => n.Id == id);
    public PropConfig? Prop(string id) => Config.Level.Props.FirstOrDefault(p => p.Id == id);
    public ZoneConfig? Zone(string id) => Config.Level.Zones.FirstOrDefault(z => z.Id == id);

    public bool IsReachable(GridPos tile) =>
        tile.X >= 0 && tile.Y >= 0 && tile.X < _width && tile.Y < _height && _reachable[(tile.Y * _width) + tile.X];

    /// <summary>True if the player can stand somewhere within <paramref name="range"/> of the centre of tile (x, y).</summary>
    public bool CanGetWithin(int x, int y, float range)
    {
        var center = new GridPos(x, y).Center;
        var reach = (int)MathF.Ceiling(range) + 1;
        for (var ty = y - reach; ty <= y + reach; ty++)
        for (var tx = x - reach; tx <= x + reach; tx++)
        {
            var tile = new GridPos(tx, ty);
            if (IsReachable(tile) && Vec2.Distance(tile.Center, center) <= range) return true;
        }

        return false;
    }

    /// <summary>Reachable tiles whose centre is within <paramref name="range"/> of the centre of tile (x, y).</summary>
    public IEnumerable<GridPos> ReachableTilesWithin(int x, int y, float range)
    {
        var center = new GridPos(x, y).Center;
        var reach = (int)MathF.Ceiling(range) + 1;
        for (var ty = y - reach; ty <= y + reach; ty++)
        for (var tx = x - reach; tx <= x + reach; tx++)
        {
            var tile = new GridPos(tx, ty);
            if (IsReachable(tile) && Vec2.Distance(tile.Center, center) <= range) yield return tile;
        }
    }

    /// <summary>Reachable tiles of a zone.</summary>
    public IEnumerable<GridPos> ReachableZoneTiles(string? zoneId)
    {
        if (zoneId is null) yield break;
        var legend = Config.Level.Legend;
        for (var y = 0; y < _height; y++)
        for (var x = 0; x < _width; x++)
            if (_reachable[(y * _width) + x] && legend[Config.Level.Rows[y][x].ToString()].Zone == zoneId) yield return new GridPos(x, y);
    }

    /// <summary>
    /// Walking distance (in tiles; diagonals √2, no corner cutting, like the A* planner) from every reachable tile to the
    /// nearest of <paramref name="sources"/>. Unreachable tiles are <see cref="float.PositiveInfinity"/>.
    /// </summary>
    public float[] WalkDistances(IEnumerable<GridPos> sources)
    {
        var dist = new float[_width * _height];
        Array.Fill(dist, float.PositiveInfinity);
        var open = new PriorityQueue<GridPos, float>();
        foreach (var s in sources.Where(IsReachable))
        {
            dist[(s.Y * _width) + s.X] = 0;
            open.Enqueue(s, 0);
        }

        while (open.TryDequeue(out var p, out var d))
        {
            if (d > dist[(p.Y * _width) + p.X]) continue;
            for (var dy = -1; dy <= 1; dy++)
            for (var dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0) continue;
                var n = new GridPos(p.X + dx, p.Y + dy);
                if (!IsReachable(n)) continue;
                if (dx != 0 && dy != 0 && (!IsReachable(new GridPos(p.X + dx, p.Y)) || !IsReachable(new GridPos(p.X, p.Y + dy)))) continue;
                var nd = d + (dx != 0 && dy != 0 ? MathF.Sqrt(2) : 1f);
                if (nd >= dist[(n.Y * _width) + n.X]) continue;
                dist[(n.Y * _width) + n.X] = nd;
                open.Enqueue(n, nd);
            }
        }

        return dist;
    }

    /// <summary>Looks a tile up in a <see cref="WalkDistances"/> result.</summary>
    public float DistanceAt(float[] distances, GridPos tile) =>
        IsReachable(tile) ? distances[(tile.Y * _width) + tile.X] : float.PositiveInfinity;

    /// <summary>True if any reachable tile belongs to the zone.</summary>
    public bool ZoneReachable(string zoneId)
    {
        var legend = Config.Level.Legend;
        for (var y = 0; y < _height; y++)
        for (var x = 0; x < _width; x++)
            if (_reachable[(y * _width) + x] && legend[Config.Level.Rows[y][x].ToString()].Zone == zoneId) return true;
        return false;
    }

    /// <summary>Checks that <paramref name="itemId"/> is set and exists.</summary>
    public IEnumerable<string> RequireItem(string? itemId)
    {
        if (string.IsNullOrEmpty(itemId)) yield return Error("needs objective.item.");
        else if (!ItemExists(itemId)) yield return Error($"uses unknown item '{itemId}'.");
    }

    /// <summary>Checks that <paramref name="zoneId"/> is set, exists and can be reached.</summary>
    public IEnumerable<string> RequireReachableZone(string? zoneId)
    {
        if (string.IsNullOrEmpty(zoneId)) yield return Error("needs objective.zone.");
        else if (Zone(zoneId) is null) yield return Error($"uses unknown zone '{zoneId}'.");
        else if (!ZoneReachable(zoneId)) yield return Error($"zone '{zoneId}' cannot be reached from the player start.");
    }
}
