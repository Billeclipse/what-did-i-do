namespace Wdid.Core.Config;

/// <summary>
/// What a deeper layer changes about roles (<c>layers.json</c>, "roles"): shorter duty times, shorter cooldowns, warier
/// real staff, uniforms in other places. Values replace the ones in <c>roles.json</c>; a missing value keeps it. The first
/// layer has none (it is the base balance).
/// </summary>
public sealed record LayerRolesConfig
{
    /// <summary>Replaces <c>duty.seconds</c>.</summary>
    public float? DutySeconds { get; init; }

    /// <summary>Replaces <c>duty.cooldownSeconds</c>.</summary>
    public float? DutyCooldownSeconds { get; init; }

    /// <summary>Replaces <c>realStaffGainMultiplier</c>.</summary>
    public float? RealStaffGainMultiplier { get; init; }

    /// <summary>Role id → the hiding spots its uniform lies at in this layer (replaces the role's <c>uniformSpots</c>).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> UniformSpots { get; init; } =
        new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>
    /// Role id → watchers of this layer who really have that job (a waiter by the kitchen door), added to the role's
    /// <c>realStaff</c>. A reserve watcher counts only while a verdict has brought it in.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> RealStaff { get; init; } =
        new Dictionary<string, IReadOnlyList<string>>();
}
