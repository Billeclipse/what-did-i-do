namespace Wdid.Core.Config;

/// <summary>How perceived anomalies become suspicion, how it fades and how it spreads (gossip).</summary>
public sealed record SuspicionConfig
{
    /// <summary>Global multiplier: suspicion += anomaly × strength × alertness × gain.</summary>
    public required float Gain { get; init; }
    public required float DecayPerSecond { get; init; }

    /// <summary>Decay only starts after this many quiet seconds.</summary>
    public required float DecayDelaySeconds { get; init; }

    /// <summary>
    /// Repeated sightings: each anomaly an NPC perceives adds 1 to its wariness (fading at <see cref="WarinessDecayPerSecond"/>),
    /// and every further gain is multiplied by 1 + min(<see cref="RepeatBonusMax"/>, wariness × <see cref="RepeatBonusPerNotice"/>).
    /// </summary>
    public required float RepeatBonusPerNotice { get; init; }
    public required float RepeatBonusMax { get; init; }
    public required float WarinessDecayPerSecond { get; init; }

    /// <summary>Searching NPCs forget more slowly.</summary>
    public required float SearchingDecayMultiplier { get; init; }
    public required float GossipRadius { get; init; }

    /// <summary>Fraction of the suspicion difference transferred per second.</summary>
    public required float GossipRatePerSecond { get; init; }

    /// <summary>Second-hand suspicion is weaker: gossip only pulls a receiver up to source × this.</summary>
    public required float GossipCeiling { get; init; }

    /// <summary>NPCs below this suspicion do not gossip.</summary>
    public required float GossipMinSuspicion { get; init; }

    /// <summary>Gossip multiplier for NPCs that are Suspicious or worse ("calls others over").</summary>
    public required float SuspiciousGossipBoost { get; init; }

    /// <summary>
    /// Witness shock: one heavy act (weight ≥ <see cref="ShockMinWeight"/>) that an NPC clearly <em>sees</em> (perception
    /// strength ≥ <see cref="ShockMinStrength"/>; hearing only shocks for a Bend within <see cref="BendShockHearingRadius"/>) lifts that witness to at least this suspicion at once,
    /// so a single blatant act matters even to someone who saw nothing before. 0 = off. The shock and alarm keys are optional
    /// (off when missing) so that data recorded before they existed still loads as the reference of a loose replay.
    /// </summary>
    public float ShockSuspicion { get; init; }
    public float ShockMinWeight { get; init; }
    public float ShockMinStrength { get; init; }

    /// <summary>A Bend within this many tiles shocks whoever hears it, as if they had seen it. 0 = off (data from before P2).</summary>
    public float BendShockHearingRadius { get; init; }

    /// <summary>Alarm: a shocked witness alerts every NPC within this many tiles that has a clear line to it. 0 = off.</summary>
    public float AlertRadius { get; init; }

    /// <summary>Share of the witness's suspicion an alerted NPC gains (second-hand: never beyond the witness's own suspicion).</summary>
    public float AlertShare { get; init; }
}
