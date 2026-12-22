namespace Wdid.Core.Config;

/// <summary>A train that waits at the platform for a while; a missed one is replaced later (time is the only cost).</summary>
public sealed record TrainScheduleConfig
{
    public required float WaitSeconds { get; init; }
    public required float NextTrainSeconds { get; init; }
}
