namespace Wdid.Core.Config;

/// <summary>
/// What the verdict on one layer does to the start of the next (<c>verdictCarry</c> in <c>layers.json</c>, keyed by
/// verdict tier): a clean verdict lets the next layer start calmer, a bad one stricter. The defaults change nothing.
/// </summary>
public sealed record VerdictCarryConfig
{
    /// <summary>
    /// Suspicion every Projection of the next layer starts with — the layer's starting Dream Tension, since tension is
    /// computed from suspicion. Keep it below <c>states.uneasyEnter</c> to start "on edge" rather than already staring.
    /// </summary>
    public float StartSuspicion { get; init; }

    /// <summary>Multiplies the next layer's suspicion gain for the whole stay (on top of the layer's own scale).</summary>
    public float SuspicionGainScale { get; init; } = 1f;

    /// <summary>
    /// Change in the number of extra watchers: negative drops that many from the end of the layer's
    /// <c>extraWatchers</c>, positive adds that many from the start of its <c>reserveWatchers</c>.
    /// </summary>
    public int Watchers { get; init; }
}
