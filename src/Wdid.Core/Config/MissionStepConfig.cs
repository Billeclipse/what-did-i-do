namespace Wdid.Core.Config;

/// <summary>One mission step: what to do, and the expected context (norm weights) while doing it.</summary>
public sealed record MissionStepConfig
{
    public required string Id { get; init; }
    public required string Text { get; init; }
    public required ObjectiveConfig Objective { get; init; }

    /// <summary>Respawn tile if the dream collapses during this step (walkable, reachable, never in a restricted zone).</summary>
    public required int CheckpointX { get; init; }
    public required int CheckpointY { get; init; }

    /// <summary>Starts the train schedule when this step begins (so the clock can already tick before the train step).</summary>
    public TrainScheduleConfig? StartTrain { get; init; }

    /// <summary>Norm id → weight. Missing norms weigh 1 (neutral); 0 makes the norm irrelevant in this step.</summary>
    public IReadOnlyDictionary<string, double> NormWeights { get; init; } = new Dictionary<string, double>();
}
