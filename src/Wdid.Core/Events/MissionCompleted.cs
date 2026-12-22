namespace Wdid.Core.Events;

/// <summary>The last mission step was completed.</summary>
public sealed record MissionCompleted(long Tick, string MissionId) : IWorldEvent;
