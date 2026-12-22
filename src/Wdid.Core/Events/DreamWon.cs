namespace Wdid.Core.Events;

/// <summary>The mission was finished in the deepest layer: the dream is won.</summary>
public sealed record DreamWon(long Tick) : IWorldEvent;
