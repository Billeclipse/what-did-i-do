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
}
