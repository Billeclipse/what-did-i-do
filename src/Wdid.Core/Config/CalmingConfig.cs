namespace Wdid.Core.Config;

/// <summary>Effects of a successful calm-down mini-game. Failure has no config on purpose: it has no effect.</summary>
public sealed record CalmingConfig
{
    /// <summary>Absolute suspicion removed from every NPC per success.</summary>
    public required float SuspicionReliefPerSuccess { get; init; }

    /// <summary>Attack pressure removed per success.</summary>
    public required float PressureReliefPerSuccess { get; init; }

    /// <summary>After this many successes in one hiding session, all hostile NPCs give up the chase (→ Searching).</summary>
    public required int SuccessesToStopChase { get; init; }

    /// <summary>Delay before the first mini-game after hiding.</summary>
    public required float StartDelaySeconds { get; init; }

    /// <summary>Pause between two mini-games.</summary>
    public required float RestSeconds { get; init; }
}
