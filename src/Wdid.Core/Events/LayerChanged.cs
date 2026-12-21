namespace Wdid.Core.Events;

/// <summary>
/// The run moved to another layer (1-based numbers): one deeper after a finished mission, or — <paramref name="KickedOut"/> —
/// one up after too many collapses (from the first layer: the same layer over again). The world was rebuilt for the new layer: new seed, mission from its first step.
/// </summary>
public sealed record LayerChanged(long Tick, int FromLayer, int ToLayer, bool KickedOut) : IWorldEvent;
