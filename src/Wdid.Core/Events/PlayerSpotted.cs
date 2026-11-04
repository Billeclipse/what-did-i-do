namespace Wdid.Core.Events;

/// <summary>A hostile or searching Projection (re)gained sight of the player.</summary>
public sealed record PlayerSpotted(long Tick, string NpcId) : IWorldEvent;
