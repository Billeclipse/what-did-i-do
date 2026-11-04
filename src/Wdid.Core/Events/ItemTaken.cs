namespace Wdid.Core.Events;

/// <summary>The player picked up an item.</summary>
public sealed record ItemTaken(long Tick, string ItemId) : IWorldEvent;
