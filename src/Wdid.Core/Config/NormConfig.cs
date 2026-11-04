namespace Wdid.Core.Config;

/// <summary>One norm ("Keep a normal pace") and the actions it considers anomalous.</summary>
public sealed record NormConfig
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required IReadOnlyList<NormActionConfig> Actions { get; init; }
}
