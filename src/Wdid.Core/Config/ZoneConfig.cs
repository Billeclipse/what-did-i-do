namespace Wdid.Core.Config;

/// <summary>A named area (café, kitchen, park…) with tags and per-norm weights that change what is normal there.</summary>
public sealed record ZoneConfig
{
    public required string Id { get; init; }

    /// <summary>Phrase used in reasons, e.g. "a quiet café".</summary>
    public required string Name { get; init; }
    public IReadOnlyList<string> Tags { get; init; } = Array.Empty<string>();

    /// <summary>Norm id → weight in this zone. Missing norms weigh 1 (neutral).</summary>
    public IReadOnlyDictionary<string, double> NormWeights { get; init; } = new Dictionary<string, double>();

    /// <summary>Busy places make people more watchful: vision range and cone angle of NPCs standing here are scaled.</summary>
    public float VisionRangeScale { get; init; } = 1f;
    public float VisionAngleScale { get; init; } = 1f;

    /// <summary>Optional crowd flow direction (x, y); walking against it is strange.</summary>
    public float FlowX { get; init; }
    public float FlowY { get; init; }
}
