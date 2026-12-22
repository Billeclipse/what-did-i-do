namespace Wdid.Core.Config;

/// <summary>What one ASCII character in <see cref="LevelConfig.Rows"/> means.</summary>
public sealed record LegendEntryConfig
{
    public required string Kind { get; init; }
    public string? Zone { get; init; }
}
