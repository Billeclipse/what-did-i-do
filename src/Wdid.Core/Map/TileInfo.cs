namespace Wdid.Core.Map;

/// <summary>Resolved, immutable description of one tile (its kind's physics plus its zone).</summary>
public sealed record TileInfo(string Kind, bool Walkable, bool Opaque, bool Jumpable, IReadOnlyList<string> Tags, string? ZoneId)
{
    /// <summary>Tile used outside the map: solid and opaque.</summary>
    public static TileInfo OutOfBounds { get; } = new("void", false, true, false, new[] { "wall" }, null);

    /// <summary>True if the tile kind carries the tag.</summary>
    public bool HasTag(string tag) => Tags.Contains(tag, StringComparer.Ordinal);
}
