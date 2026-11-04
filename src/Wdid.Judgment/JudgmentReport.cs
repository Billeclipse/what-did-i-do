namespace Wdid.Judgment;

/// <summary>
/// Output of a <see cref="Judge{TContext}"/>: every non-zero result plus the aggregate.
/// Keeping the individual results lets the game explain *why* the total is what it is.
/// </summary>
/// <param name="Results">Non-zero results, in rule order.</param>
/// <param name="Total">Aggregated score 0..1.</param>
public sealed record JudgmentReport(IReadOnlyList<JudgmentResult> Results, double Total)
{
    /// <summary>A report with no findings.</summary>
    public static JudgmentReport Empty { get; } = new(Array.Empty<JudgmentResult>(), 0);

    /// <summary>The result with the highest weighted score, if any.</summary>
    public JudgmentResult? Strongest => Results.Count == 0 ? null : Results.MaxBy(r => r.WeightedScore);

    /// <summary>True when at least one rule found something.</summary>
    public bool HasFindings => Results.Count > 0;
}
