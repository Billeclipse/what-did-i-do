using Wdid.Core.Config;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// The pure transition function of the Projection state machine
/// (Friendly → Uneasy → Suspicious → Hostile → Searching → Calming → Friendly).
/// Every rising threshold has a lower falling one (hysteresis) and a state must be held for a minimum time,
/// so NPCs never flicker. At most one transition per call, so states are always passed through in order.
/// </summary>
public static class NpcStateMachine
{
    /// <summary>Returns the next mood (or the current one).</summary>
    /// <param name="mood">Current mood.</param>
    /// <param name="suspicion">Current suspicion 0..1.</param>
    /// <param name="secondsInMood">Time spent in the current mood.</param>
    /// <param name="seesPlayer">Whether the NPC sees the player this tick.</param>
    /// <param name="unseenSeconds">Seconds since the NPC last saw the player.</param>
    /// <param name="cfg">Thresholds.</param>
    public static NpcMood Next(NpcMood mood, float suspicion, float secondsInMood, bool seesPlayer, float unseenSeconds, NpcStateConfig cfg)
    {
        if (secondsInMood < cfg.MinStateSeconds) return mood;
        return mood switch
        {
            NpcMood.Friendly when suspicion >= cfg.UneasyEnter => NpcMood.Uneasy,
            NpcMood.Uneasy when suspicion >= cfg.SuspiciousEnter => NpcMood.Suspicious,
            NpcMood.Uneasy when suspicion < cfg.UneasyExit => NpcMood.Calming,
            NpcMood.Suspicious when suspicion >= cfg.HostileEnter => NpcMood.Hostile,
            NpcMood.Suspicious when suspicion < cfg.SuspiciousExit => NpcMood.Uneasy,
            NpcMood.Hostile when unseenSeconds >= cfg.LoseSightSeconds || suspicion < cfg.SearchingExit => NpcMood.Searching,
            NpcMood.Searching when seesPlayer && suspicion >= cfg.SuspiciousEnter => NpcMood.Hostile,
            NpcMood.Searching when suspicion < cfg.SearchingExit => NpcMood.Calming,
            NpcMood.Calming when suspicion >= cfg.UneasyEnter => NpcMood.Uneasy,
            NpcMood.Calming when suspicion < cfg.FriendlyBelow => NpcMood.Friendly,
            _ => mood,
        };
    }
}
