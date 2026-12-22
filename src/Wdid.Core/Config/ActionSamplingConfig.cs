namespace Wdid.Core.Config;

/// <summary>
/// How continuous behaviour (running, standing on a table, lingering…) is turned into discrete action records.
/// </summary>
public sealed record ActionSamplingConfig
{
    /// <summary>Continuous behaviours emit one record per this many seconds.</summary>
    public required float SampleSeconds { get; init; }

    /// <summary>Player within this distance of the same NPC counts as lingering near them.</summary>
    public required float LingerRadius { get; init; }

    /// <summary>Lingering only counts while the player faces the NPC (dot of facing and direction ≥ this): staring, not being passed by.</summary>
    public required float LingerFacingDot { get; init; }

    /// <summary>Seconds near the same NPC before it becomes "lingering".</summary>
    public required float LingerSeconds { get; init; }

    /// <summary>Movement whose dot product with a zone's flow is below this counts as "against the flow".</summary>
    public required float AgainstFlowDot { get; init; }

    /// <summary>While the player is in a zone carrying one of these tags, an "in_zone" record is sampled.</summary>
    public required IReadOnlyList<string> SampledZoneTags { get; init; }
}
