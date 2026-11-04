using Wdid.Core.Judging;

namespace Wdid.Core.Events;

/// <summary>A Projection perceived an anomaly (saw it, or heard it through walls).</summary>
public sealed record AnomalyNoticed(long Tick, string NpcId, Anomaly Anomaly, float Strength, bool Heard) : IWorldEvent;
