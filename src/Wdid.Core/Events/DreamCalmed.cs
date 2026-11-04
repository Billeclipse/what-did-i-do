namespace Wdid.Core.Events;

/// <summary>The last hostile Projection stopped being hostile.</summary>
public sealed record DreamCalmed(long Tick) : IWorldEvent;
