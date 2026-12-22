namespace Wdid.Core.Events;

/// <summary>The player bent (or un-bent) a prop with the dream ability.</summary>
public sealed record PropBent(long Tick, string PropId, bool Bent) : IWorldEvent;
