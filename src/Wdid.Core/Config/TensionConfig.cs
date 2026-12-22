namespace Wdid.Core.Config;

/// <summary>Global Dream Tension (0..100): weighted NPC suspicion plus hostility bonus plus attack pressure.</summary>
public sealed record TensionConfig
{
    /// <summary>Tension contributed by the average NPC suspicion (0..1 → 0..this).</summary>
    public required float AverageSuspicionWeight { get; init; }

    /// <summary>Tension contributed by the single most suspicious NPC.</summary>
    public required float MaxSuspicionWeight { get; init; }
    public required float HostileBonus { get; init; }

    /// <summary>Pressure added per hostile attack.</summary>
    public required float AttackPressure { get; init; }
    public required float PressureDecayPerSecond { get; init; }
    public required float CollapseAt { get; init; }

    /// <summary>
    /// Suspicion an NPC keeps through a dream collapse (capped at what it had): the town doesn't forget a scene completely, so
    /// a collapse is never a free reset. At or above <c>states.uneasyEnter</c> those NPCs come back Uneasy.
    /// </summary>
    public required float CollapseResidualSuspicion { get; init; }
}
