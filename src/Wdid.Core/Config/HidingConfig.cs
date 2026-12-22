namespace Wdid.Core.Config;

/// <summary>Hiding rules.</summary>
public sealed record HidingConfig
{
    /// <summary>Max distance to a hiding spot to use it.</summary>
    public required float HideRange { get; init; }

    /// <summary>While the dream is hostile, hiding spots within this many tiles stand out. 0 = off (data from before P2).</summary>
    public float MarkRange { get; init; }

    /// <summary>Asking to leave is ignored this long after hiding, so a second press in panic does not undo the first. 0 = off.</summary>
    public float StaySeconds { get; init; }
}
