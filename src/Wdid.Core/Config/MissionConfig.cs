namespace Wdid.Core.Config;

/// <summary>A mission: ordered steps, each redefining what counts as normal.</summary>
public sealed record MissionConfig
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required IReadOnlyList<MissionStepConfig> Steps { get; init; }

    /// <summary>How the train comes and goes, or null for data in which it is simply there or not.</summary>
    public TrainConfig? Train { get; init; }
}
