using Wdid.Core.Judging;

namespace Wdid.Core.Events;

/// <summary>
/// A Projection perceived an anomaly (saw it, or heard it through walls). <paramref name="Gain"/> is the suspicion it
/// added (after the repeat bonus and clamping), so tuning tools can explain every rise.
/// </summary>
public sealed record AnomalyNoticed(long Tick, string NpcId, Anomaly Anomaly, float Strength, bool Heard,
    float Gain = 0, float Distance = 0, float Repeat = 1, float SuspicionAfter = 0) : IWorldEvent;
