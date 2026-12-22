namespace Wdid.Core.Config;

/// <summary>
/// One role ("Waiter"): where it belongs, where its uniform lies, who the real staff are, and which acts it makes
/// normal (or stranger) inside its home zones. Outside them it gives nothing and wearing it is itself odd.
/// </summary>
public sealed record RoleConfig
{
    public required string Id { get; init; }
    public required string Name { get; init; }

    /// <summary>Zones where the role belongs: its overrides apply here, and entering any other zone in it is strange.</summary>
    public required IReadOnlyList<string> HomeZones { get; init; }

    /// <summary>Hiding spots where its uniform lies: hidden there, the player can put it on.</summary>
    public required IReadOnlyList<string> UniformSpots { get; init; }

    /// <summary>
    /// The zones the uniform is the way into. Its uniform spots must be reachable without setting foot in them: a disguise
    /// that lies behind the door it opens is worth nothing. Empty = not checked.
    /// </summary>
    public IReadOnlyList<string> Opens { get; init; } = Array.Empty<string>();

    /// <summary>NPCs who really have this job: they gain more from what they notice and always notice an ignored duty they can see.</summary>
    public IReadOnlyList<string> RealStaff { get; init; } = Array.Empty<string>();

    /// <summary>NPCs the role serves (customers, passengers): seeing the player nearby in a home zone, they may raise a request.</summary>
    public IReadOnlyList<string> Requesters { get; init; } = Array.Empty<string>();

    /// <summary>How the role changes the score of acts the norms already judge.</summary>
    public IReadOnlyList<RoleNormOverrideConfig> Overrides { get; init; } = Array.Empty<RoleNormOverrideConfig>();
}
