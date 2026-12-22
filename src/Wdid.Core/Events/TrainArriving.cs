namespace Wdid.Core.Events;

/// <summary>The train comes into view and starts to brake; it stands when its arrive time is over (sound and light start here).</summary>
public sealed record TrainArriving(long Tick) : IWorldEvent;
