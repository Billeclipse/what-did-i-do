namespace Wdid.Core.Config;

/// <summary>An item that can be picked up.</summary>
public sealed record ItemConfig
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }

    /// <summary>How strange it is to take it (0 = free to take).</summary>
    public required double TheftScore { get; init; }

    /// <summary>Id of the locked prop that contains it, or null.</summary>
    public string? LockedBy { get; init; }

    /// <summary>Id of the NPC carrying it at the start (it can be pickpocketed), or null if it lies at (X, Y).</summary>
    public string? CarriedBy { get; init; }
}
