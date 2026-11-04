namespace Wdid.Core.Events;

/// <summary>The hostile episode ended: no Projection is hostile or searching any more.</summary>
public sealed record DreamCalmed(long Tick) : IWorldEvent;
