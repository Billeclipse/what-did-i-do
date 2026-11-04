namespace Wdid.Core.Config;

/// <summary>One mission step: what to do, and the expected context (norm weights) while doing it.</summary>
public sealed record MissionStepConfig
{
    public required string Id { get; init; }
    public required string Text { get; init; }
    public required ObjectiveConfig Objective { get; init; }

    /// <summary>Norm id → weight. Missing norms weigh 1 (neutral); 0 makes the norm irrelevant in this step.</summary>
    public IReadOnlyDictionary<string, double> NormWeights { get; init; } = new Dictionary<string, double>();
}
