using Wdid.Core.Geometry;

namespace Wdid.Core.Events;

/// <summary>A hostile Projection hit the player (push-back + tension).</summary>
public sealed record PlayerAttacked(long Tick, string NpcId, Vec2 Push) : IWorldEvent;
