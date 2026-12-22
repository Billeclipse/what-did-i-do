namespace Wdid.Core.Config;

/// <summary>How Projections move and re-plan paths (per-NPC walk speed lives in the level file).</summary>
public sealed record NpcMovementConfig
{
    /// <summary>Distance at which a path node counts as reached.</summary>
    public required float ArriveDistance { get; init; }

    /// <summary>Speed of hostile NPCs chasing the player.</summary>
    public required float ChaseSpeed { get; init; }

    /// <summary>Speed of suspicious NPCs following the player.</summary>
    public required float FollowSpeed { get; init; }

    /// <summary>Speed of searching NPCs.</summary>
    public required float SearchSpeed { get; init; }

    /// <summary>How often a moving target (the player) is re-pathed.</summary>
    public required float RepathSeconds { get; init; }
}
