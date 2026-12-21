namespace Wdid.Core.Config;

/// <summary>
/// The rules that make being chased matter (milestone P1): limited breath, no mission progress while the dream is hostile,
/// and a collapse that costs something. Every default is "off", because playtest data recorded before these rules has no
/// such block and must keep replaying exactly.
/// </summary>
public sealed record PressureConfig
{
    /// <summary>Seconds of running (or jumping) from full breath until winded; 0 = unlimited.</summary>
    public float SprintSeconds { get; init; }

    /// <summary>Seconds from empty to full breath. Once winded, the player can't run or jump until it is full again.</summary>
    public float SprintRecoverSeconds { get; init; }

    /// <summary>While the dream is hostile (someone chases or searches) no mission step completes.</summary>
    public bool HostileBlocksMission { get; init; }

    /// <summary>Seconds of darkness after a collapse: the town stands still and the player cannot act.</summary>
    public float BlackoutSeconds { get; init; }

    /// <summary>A collapse also puts every Projection back where it was (and what it was doing) when the step began.</summary>
    public bool CollapseReturnsNpcs { get; init; }
}
