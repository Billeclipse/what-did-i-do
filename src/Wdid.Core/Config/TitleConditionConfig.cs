namespace Wdid.Core.Config;

/// <summary>A bound on one number of the run (names: <c>RunStats</c>), so titles are tuned in data like everything else.</summary>
public sealed record TitleConditionConfig
{
    public required string Stat { get; init; }
    public double? Min { get; init; }
    public double? Max { get; init; }
}
