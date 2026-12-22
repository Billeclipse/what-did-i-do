using Wdid.Core.Config;

namespace Wdid.Core.Summary;

/// <summary>Picks the words of the final screen from <see cref="TitlesConfig"/>: the title a run earned and the next goal.</summary>
public static class RunWords
{
    /// <summary>The first title whose conditions all hold, or null for data without titles.</summary>
    public static TitleConfig? TitleFor(GameConfig config, IReadOnlyDictionary<string, double> stats) =>
        config.Titles?.Titles.FirstOrDefault(t => t.When.All(c => stats[c.Stat] >= (c.Min ?? double.MinValue) && stats[c.Stat] <= (c.Max ?? double.MaxValue)));

    /// <summary>What to try next: the next milder verdict than the best so far, then a better time. Null for data without titles or a run without a verdict.</summary>
    public static string? NextGoal(GameConfig config, BestResult? overall)
    {
        if (config.Titles is not { } words || config.Verdicts is not { } verdicts || overall?.Verdict is null) return null;
        var reached = verdicts.Tiers.ToList().FindIndex(t => t.Id == overall.Verdict);
        if (reached < 0) return null;
        return reached > 0
            ? words.Goals[verdicts.Tiers[reached - 1].Id]
            : words.Goals[TitlesConfig.FasterGoal].Replace("{time}", Clock(overall.Seconds));
    }

    /// <summary>Seconds as a player reads them: 5:42.</summary>
    public static string Clock(double seconds)
    {
        var whole = (int)Math.Round(seconds);
        return $"{whole / 60}:{whole % 60:00}";
    }
}
