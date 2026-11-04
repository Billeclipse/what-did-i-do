namespace Wdid.Core.Events;

/// <summary>Tension reached the maximum: the dream collapsed and the player respawns at the step checkpoint.</summary>
public sealed record DreamCollapsed(long Tick, int StepIndex) : IWorldEvent;
