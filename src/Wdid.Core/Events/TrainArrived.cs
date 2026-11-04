namespace Wdid.Core.Events;

/// <summary>A train arrived at the platform.</summary>
public sealed record TrainArrived(long Tick) : IWorldEvent;
