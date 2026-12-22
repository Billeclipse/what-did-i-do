namespace Wdid.Core.Events;

/// <summary>The train's doors start to open (just before it can be boarded) or to close (as it departs).</summary>
public sealed record TrainDoorsMoved(long Tick, bool Open) : IWorldEvent;
