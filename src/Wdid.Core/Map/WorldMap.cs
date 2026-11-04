using Wdid.Core.Config;
using Wdid.Core.Geometry;

namespace Wdid.Core.Map;

/// <summary>
/// The static tile grid of a level (walls, floors, furniture, zones), built from <see cref="LevelConfig"/>.
/// Core owns it so line of sight and pathfinding run without an engine.
/// </summary>
public sealed class WorldMap
{
    private readonly TileInfo[] _tiles;
    private readonly Dictionary<string, ZoneConfig> _zones;

    /// <summary>Builds the grid from level data (assumed validated).</summary>
    public WorldMap(LevelConfig level)
    {
        Height = level.Rows.Count;
        Width = Height == 0 ? 0 : level.Rows[0].Length;
        _zones = level.Zones.ToDictionary(z => z.Id);
        _tiles = new TileInfo[Width * Height];
        var cache = new Dictionary<char, TileInfo>();
        for (var y = 0; y < Height; y++)
        for (var x = 0; x < Width; x++)
        {
            var ch = level.Rows[y][x];
            if (!cache.TryGetValue(ch, out var tile))
            {
                var entry = level.Legend[ch.ToString()];
                var kind = level.TileKinds[entry.Kind];
                tile = new TileInfo(entry.Kind, kind.Walkable, kind.Opaque, kind.Jumpable, kind.Tags, entry.Zone);
                cache[ch] = tile;
            }

            _tiles[(y * Width) + x] = tile;
        }
    }

    public int Width { get; }
    public int Height { get; }

    /// <summary>All zones by id.</summary>
    public IReadOnlyDictionary<string, ZoneConfig> Zones => _zones;

    public bool InBounds(GridPos p) => p.X >= 0 && p.Y >= 0 && p.X < Width && p.Y < Height;

    /// <summary>Tile at a grid position (solid "void" outside the map).</summary>
    public TileInfo TileAt(GridPos p) => InBounds(p) ? _tiles[(p.Y * Width) + p.X] : TileInfo.OutOfBounds;

    /// <summary>Tile under a world position.</summary>
    public TileInfo TileAt(Vec2 p) => TileAt(GridPos.FromWorld(p));

    public bool IsWalkable(GridPos p) => TileAt(p).Walkable;
    public bool IsOpaque(GridPos p) => TileAt(p).Opaque;

    /// <summary>Zone config at a world position, or null.</summary>
    public ZoneConfig? ZoneAt(Vec2 p) => TileAt(p).ZoneId is { } id ? _zones[id] : null;

    /// <summary>Zone config by id, or null.</summary>
    public ZoneConfig? Zone(string? id) => id is not null && _zones.TryGetValue(id, out var z) ? z : null;

    /// <summary>True if the zone carries the tag.</summary>
    public bool ZoneHasTag(string? zoneId, string tag) => Zone(zoneId)?.Tags.Contains(tag) == true;
}
