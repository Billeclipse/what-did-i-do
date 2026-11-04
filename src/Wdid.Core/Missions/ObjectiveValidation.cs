using Wdid.Core.Config;
using Wdid.Core.Geometry;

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

    public ObjectiveValidation(GameConfig config, bool[] reachable, int width, int height)
    {
        Config = config;
        _reachable = reachable;
        _width = width;
        _height = height;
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
