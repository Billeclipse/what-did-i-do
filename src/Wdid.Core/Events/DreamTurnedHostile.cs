namespace Wdid.Core.Events;

/// <summary>The first Projection turned hostile (a new hostile episode began).</summary>
public sealed record DreamTurnedHostile(long Tick) : IWorldEvent;
