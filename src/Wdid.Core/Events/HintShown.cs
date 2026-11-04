namespace Wdid.Core.Events;

/// <summary>The world explains itself to the player ("The cabinet is locked", "The guard checks tickets").</summary>
public sealed record HintShown(long Tick, string Text) : IWorldEvent;
