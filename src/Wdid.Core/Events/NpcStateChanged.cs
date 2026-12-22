using Wdid.Core.State;

namespace Wdid.Core.Events;

/// <summary>A Projection moved to another state of its state machine.</summary>
public sealed record NpcStateChanged(long Tick, string NpcId, NpcMood From, NpcMood To) : IWorldEvent;
