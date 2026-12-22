namespace Wdid.Core.Config;

/// <summary>
/// The roles a player can wear (<c>roles.json</c>). A role changes what counts as strange — for whoever doesn't know it
/// is a costume. Optional: data without it (every recording made before roles existed) has no roles at all.
/// </summary>
public sealed record RolesConfig
{
    /// <summary>Seconds it takes to put a uniform on or take it off (hidden at a uniform spot).</summary>
    public required float ChangeSeconds { get; init; }

    /// <summary>
    /// How much more an NPC that saw you change gains from what it notices: it judges you by your own norms (the role gives
    /// nothing in front of it) and every such act counts this many times over.
    /// </summary>
    public required float KnownDisguiseGainMultiplier { get; init; }

    /// <summary>
    /// How much more the real staff of the worn role gain from what they notice (they watch the new colleague closely):
    /// only acts that are still strange for the role, since they are fooled otherwise. Per layer in <c>layers.json</c>.
    /// </summary>
    public float RealStaffGainMultiplier { get; init; } = 1f;

    /// <summary>Requests from the people a role serves, or null for roles without duties.</summary>
    public DutyConfig? Duty { get; init; }

    /// <summary>Wearing a uniform where it does not belong is noted once per zone and stay in a layer, not at every border.</summary>
    public bool OutOfPlaceOnce { get; init; }

    public required IReadOnlyList<RoleConfig> Roles { get; init; }
}
