namespace Wdid.Core.Config;

/// <summary>The words of the final screen (<c>titles.json</c>, milestone V1): titles for how a run was played, and what to try next.</summary>
public sealed record TitlesConfig
{
    /// <summary>The goal that stands in once the mildest verdict was reached.</summary>
    public const string FasterGoal = "faster";

    /// <summary>In order: the first whose conditions all hold is given; the last has none.</summary>
    public required IReadOnlyList<TitleConfig> Titles { get; init; }

    /// <summary>The next goal by the verdict tier that has not been reached yet, and <see cref="FasterGoal"/>.</summary>
    public required IReadOnlyDictionary<string, string> Goals { get; init; }
}
