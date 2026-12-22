namespace Wdid.Core.Config;

/// <summary>A place to hide (bush, phone booth, restroom, crowd, kiosk).</summary>
public sealed record HidingSpotConfig
{
    public required string Id { get; init; }
    public required string Kind { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }

    /// <summary>How strange it is to be seen hiding here (0 for a restroom, higher for a bush).</summary>
    public required double HideAnomaly { get; init; }
}
