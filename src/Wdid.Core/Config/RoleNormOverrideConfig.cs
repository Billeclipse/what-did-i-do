namespace Wdid.Core.Config;

/// <summary>
/// "For a waiter, walking into the kitchen scores 0": replaces the base score of a norm's entries for one action (with
/// optional tag filters), in the role's home zones or in a subset of them. The step and zone weights still apply.
/// </summary>
public sealed record RoleNormOverrideConfig
{
    /// <summary>Id of the norm whose entries are overridden.</summary>
    public required string Norm { get; init; }

    /// <summary>Action type the override applies to (an entry of the norm must judge it).</summary>
    public required string Action { get; init; }

    /// <summary>All of these tags must be on the action.</summary>
    public IReadOnlyList<string> RequiredTags { get; init; } = Array.Empty<string>();

    /// <summary>The override applies only if none of these tags are on the action.</summary>
    public IReadOnlyList<string> ExcludedTags { get; init; } = Array.Empty<string>();

    /// <summary>Zones where it applies; empty = all of the role's home zones.</summary>
    public IReadOnlyList<string> Zones { get; init; } = Array.Empty<string>();

    /// <summary>The base score (0..1) the matching entries get instead of their own; 0 = normal for the role.</summary>
    public required double Score { get; init; }
}
