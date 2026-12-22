namespace Wdid.Core.Events;

/// <summary>A locked prop was opened (with its key, or bent open).</summary>
public sealed record PropUnlocked(long Tick, string PropId, bool Bent) : IWorldEvent;
