namespace Wdid.Core.Events;

/// <summary>The player tried to bend a prop that does not give way in this layer: it shudders, loudly, and holds.</summary>
public sealed record BendResisted(long Tick, string PropId) : IWorldEvent;
