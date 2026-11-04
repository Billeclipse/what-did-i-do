namespace Wdid.Core.Config;

/// <summary>Vision cones and hearing of Projections.</summary>
public sealed record PerceptionConfig
{
    public required float VisionRange { get; init; }
    public required float VisionHalfAngleDegrees { get; init; }

    /// <summary>Perception strength at distance 0.</summary>
    public required float VisionStrength { get; init; }

    /// <summary>Fraction of strength lost at the edge of the range (linear).</summary>
    public required float VisionFalloff { get; init; }

    /// <summary>Loud actions are heard through walls within this radius × loudness.</summary>
    public required float HearingRadius { get; init; }
    public required float HearingStrength { get; init; }
}
