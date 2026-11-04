namespace Wdid.Core.Events;

/// <summary>The player left a hiding spot (Forced = a searching NPC found them).</summary>
public sealed record PlayerLeftHiding(long Tick, string SpotId, bool Forced) : IWorldEvent;
