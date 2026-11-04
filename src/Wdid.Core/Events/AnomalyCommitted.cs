using Wdid.Core.Judging;

namespace Wdid.Core.Events;

/// <summary>The player did something out of the ordinary (whether or not anyone noticed).</summary>
public sealed record AnomalyCommitted(long Tick, Anomaly Anomaly) : IWorldEvent;
