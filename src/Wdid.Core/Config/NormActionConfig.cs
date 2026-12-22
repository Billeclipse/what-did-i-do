namespace Wdid.Core.Config;

/// <summary>
/// "This action, under these conditions, is this strange." The base score is multiplied by the
/// mission-step weight and the zone weight of the owning norm.
/// </summary>
public sealed record NormActionConfig
{
    /// <summary>Action type id to match (e.g. "run").</summary>
    public required string Action { get; init; }

    /// <summary>All of these tags must be on the action.</summary>
    public IReadOnlyList<string> RequiredTags { get; init; } = Array.Empty<string>();

    /// <summary>The action matches only if none of these tags are on it.</summary>
    public IReadOnlyList<string> ExcludedTags { get; init; } = Array.Empty<string>();

    /// <summary>The zone where it happened must carry all of these tags.</summary>
    public IReadOnlyList<string> RequiredZoneTags { get; init; } = Array.Empty<string>();

    /// <summary>Base anomaly score 0..1.</summary>
    public required double Score { get; init; }

    /// <summary>If set, the score is read from this numeric action property instead (e.g. an item's theft score).</summary>
    public string? ScoreProperty { get; init; }

    /// <summary>0 = silent, 1 = heard across the full hearing radius, even through walls.</summary>
    public required double Loudness { get; init; }

    /// <summary>Reason template; {zone} and {target} are replaced.</summary>
    public required string Reason { get; init; }

    /// <summary>Short toast shown when an NPC notices it ("Someone saw you run").</summary>
    public required string NoticeText { get; init; }

    /// <summary>What the dream says after a loss this act led to ("They saw you jump the barrier."); {zone} and {target} are replaced.</summary>
    public string? LossText { get; init; }
}
