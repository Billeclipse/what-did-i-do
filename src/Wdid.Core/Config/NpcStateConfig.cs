namespace Wdid.Core.Config;

/// <summary>
/// Thresholds of the Projection state machine. Every "enter" threshold has a lower "exit" threshold (hysteresis),
/// and a minimum time in state, so NPCs never flicker between two states.
/// </summary>
public sealed record NpcStateConfig
{
    public required float UneasyEnter { get; init; }
    public required float UneasyExit { get; init; }
    public required float SuspiciousEnter { get; init; }
    public required float SuspiciousExit { get; init; }
    public required float HostileEnter { get; init; }

    /// <summary>Searching NPCs give up (→ Calming) below this.</summary>
    public required float SearchingExit { get; init; }

    /// <summary>Calming NPCs become Friendly below this.</summary>
    public required float FriendlyBelow { get; init; }
    public required float MinStateSeconds { get; init; }

    /// <summary>Hostile NPCs switch to Searching after not seeing the player this long.</summary>
    public required float LoseSightSeconds { get; init; }
    public required float FollowDistance { get; init; }
    public required float AttackRange { get; init; }
    public required float AttackCooldownSeconds { get; init; }

    /// <summary>Searching NPCs consider hiding spots within this radius of the last known position.</summary>
    public required float SearchRadius { get; init; }

    /// <summary>Chance (× alertness) that a searching NPC checks a nearby hiding spot.</summary>
    public required float SearchCheckChance { get; init; }
    public required float InspectSeconds { get; init; }

    /// <summary>How long a gatekeeper takes to check a ticket before stepping aside.</summary>
    public required float TicketCheckSeconds { get; init; }
}
