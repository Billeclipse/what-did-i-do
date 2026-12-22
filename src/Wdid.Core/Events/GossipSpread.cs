namespace Wdid.Core.Events;

/// <summary>
/// Diagnostics only (published when <c>World.Diagnostics</c> is on): suspicion an NPC picked up this tick from watching a
/// more suspicious neighbour.
/// </summary>
public sealed record GossipSpread(long Tick, string NpcId, string FromNpcId, float Amount) : IWorldEvent;
