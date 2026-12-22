namespace Wdid.Core.State;

/// <summary>
/// Projection state machine: Friendly → Uneasy → Suspicious → Hostile → Searching → Calming → Friendly.
/// Thresholds live in <c>NpcStateConfig</c>.
/// </summary>
public enum NpcMood
{
    Friendly,
    Uneasy,
    Suspicious,
    Hostile,
    Searching,
    Calming,
}
