namespace Wdid.Core.Config;

/// <summary>How perceived anomalies become suspicion, how it fades and how it spreads (gossip).</summary>
public sealed record SuspicionConfig
{
    /// <summary>Global multiplier: suspicion += anomaly × strength × alertness × gain.</summary>
    public required float Gain { get; init; }
    public required float DecayPerSecond { get; init; }

    /// <summary>Decay only starts after this many quiet seconds.</summary>
    public required float DecayDelaySeconds { get; init; }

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
}
