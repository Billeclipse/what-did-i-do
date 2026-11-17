namespace Wdid.Judgment;

/// <summary>
/// Turns a judged score into a <see cref="Verdict"/>: an ordered list of tiers, mildest first, each taking the scores
/// below its bound and the last one taking the rest. Separate from the rules so the same scale can name a single stretch
/// of play and the average of several.
/// </summary>
public sealed class VerdictScale
{
    private readonly IReadOnlyList<VerdictTier> _tiers;

    /// <summary>Creates a scale. Bounds must rise; only the last tier may (and must) be unbounded.</summary>
    public VerdictScale(IEnumerable<VerdictTier> tiers)
    {
        _tiers = tiers.ToArray();
        if (_tiers.Count == 0) throw new ArgumentException("A verdict scale needs at least one tier.", nameof(tiers));
        if (_tiers.GroupBy(t => t.Id).Any(g => g.Count() > 1)) throw new ArgumentException("Verdict tier ids must be unique.", nameof(tiers));
        if (_tiers[^1].Below is not null) throw new ArgumentException("The last verdict tier must have no bound: it takes every remaining score.", nameof(tiers));
        for (var i = 0; i < _tiers.Count - 1; i++)
        {
            if (_tiers[i].Below is not { } bound) throw new ArgumentException($"Verdict tier '{_tiers[i].Id}' needs a bound: only the last tier is open.", nameof(tiers));
            if (i > 0 && !(bound > _tiers[i - 1].Below)) throw new ArgumentException($"Verdict tier '{_tiers[i].Id}' must have a higher bound than the tier before it.", nameof(tiers));
        }
    }

    /// <summary>The tiers, mildest first.</summary>
    public IReadOnlyList<VerdictTier> Tiers => _tiers;

    /// <summary>The tier a score falls into.</summary>
    public VerdictTier TierFor(double score)
    {
        foreach (var tier in _tiers)
            if (tier.Below is not { } bound || score < bound) return tier;
        return _tiers[^1];
    }

    /// <summary>The verdict for one judged report (its <see cref="JudgmentReport.Total"/> is the score).</summary>
    public Verdict Of(JudgmentReport report) => new(TierFor(report.Total), report.Total, report);

    /// <summary>
    /// The verdict over several judged stretches: the mean of their scores on this scale, with all their findings.
    /// Null when there is nothing to combine.
    /// </summary>
    public Verdict? Overall(IReadOnlyCollection<Verdict> parts)
    {
        if (parts.Count == 0) return null;
        var score = parts.Average(p => p.Score);
        return new Verdict(TierFor(score), score, new JudgmentReport(parts.SelectMany(p => p.Report.Results).ToList(), score));
    }
}
