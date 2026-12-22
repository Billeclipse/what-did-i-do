namespace Wdid.Core.Events;

/// <summary>A mission step was completed.</summary>
public sealed record MissionStepCompleted(long Tick, int StepIndex, string StepId) : IWorldEvent;
