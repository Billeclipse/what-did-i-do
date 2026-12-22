namespace Wdid.Core.Events;

/// <summary>A new mission step began (context changes).</summary>
public sealed record MissionStepStarted(long Tick, int StepIndex, string StepId, string Text) : IWorldEvent;
