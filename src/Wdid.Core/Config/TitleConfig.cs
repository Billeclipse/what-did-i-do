namespace Wdid.Core.Config;

/// <summary>One title a run can earn, so that two players who both won still get to compare something.</summary>
public sealed record TitleConfig
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Text { get; init; }

    /// <summary>All of these must hold; empty = always.</summary>
    public IReadOnlyList<TitleConditionConfig> When { get; init; } = Array.Empty<TitleConditionConfig>();
}
