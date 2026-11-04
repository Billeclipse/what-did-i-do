namespace Wdid.Core.Events;

/// <summary>The train left without the player (the next one comes later).</summary>
public sealed record TrainDeparted(long Tick) : IWorldEvent;
