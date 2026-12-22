namespace Wdid.Core.Config;

/// <summary>Physical properties of a kind of tile (floor, wall, table…).</summary>
public sealed record TileKindConfig
{
    public required bool Walkable { get; init; }
    public required bool Opaque { get; init; }

    /// <summary>Not walkable, but the player can jump onto/over it (tables, benches, ticket barriers).</summary>
    public bool Jumpable { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();
}
