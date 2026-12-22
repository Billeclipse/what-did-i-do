namespace Wdid.Core.Events;

/// <summary>The player entered a hiding spot.</summary>
public sealed record PlayerHidden(long Tick, string SpotId) : IWorldEvent;
