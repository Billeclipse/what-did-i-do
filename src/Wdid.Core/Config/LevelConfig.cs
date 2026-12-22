namespace Wdid.Core.Config;

/// <summary>
/// A level as data: an ASCII tile grid with a legend, zones, and the objects/NPCs placed on it.
/// ASCII keeps the map diffable and editable without tools.
/// </summary>
public sealed record LevelConfig
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required IReadOnlyDictionary<string, TileKindConfig> TileKinds { get; init; }

    /// <summary>Single-character key → tile kind + zone.</summary>
    public required IReadOnlyDictionary<string, LegendEntryConfig> Legend { get; init; }
    public required IReadOnlyList<string> Rows { get; init; }
    public required IReadOnlyList<ZoneConfig> Zones { get; init; }
    public required int PlayerStartX { get; init; }
    public required int PlayerStartY { get; init; }
    public IReadOnlyList<HidingSpotConfig> HidingSpots { get; init; } = Array.Empty<HidingSpotConfig>();
    public IReadOnlyList<ItemConfig> Items { get; init; } = Array.Empty<ItemConfig>();
    public IReadOnlyList<PropConfig> Props { get; init; } = Array.Empty<PropConfig>();
    public IReadOnlyList<NpcConfig> Npcs { get; init; } = Array.Empty<NpcConfig>();
}
