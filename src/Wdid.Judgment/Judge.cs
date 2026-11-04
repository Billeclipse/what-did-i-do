namespace Wdid.Judgment;

/// <summary>
/// Runs a fixed set of rules and aggregates their findings.
/// Used live (judge each action as it happens) and after the fact (re-judge a whole log for a verdict).
/// </summary>
/// <typeparam name="TContext">Game-specific context.</typeparam>
public sealed class Judge<TContext>
{
    private readonly IReadOnlyList<IJudgmentRule<TContext>> _rules;

    /// <summary>Creates a judge over the given rules.</summary>
    public Judge(IEnumerable<IJudgmentRule<TContext>> rules, JudgmentAggregation aggregation = JudgmentAggregation.Sum)
    {
        _rules = rules.ToArray();
        Aggregation = aggregation;
        var duplicate = _rules.GroupBy(r => r.RuleId).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null) throw new ArgumentException($"Duplicate rule id '{duplicate.Key}'.", nameof(rules));
    }

    /// <summary>How findings are combined into <see cref="JudgmentReport.Total"/>.</summary>
    public JudgmentAggregation Aggregation { get; }

    /// <summary>The rules, in evaluation order.</summary>
    public IReadOnlyList<IJudgmentRule<TContext>> Rules => _rules;

    /// <summary>Judges a single action.</summary>
    public JudgmentReport Evaluate(ActionRecord action, ActionLog history, TContext context)
    {
        var input = new JudgmentInput<TContext>(action, history, context);
        var results = new List<JudgmentResult>();
        foreach (var rule in _rules)
            results.AddRange(rule.Evaluate(input).Where(r => r.WeightedScore > 0));
        return results.Count == 0 ? JudgmentReport.Empty : new JudgmentReport(results, Aggregate(results.Select(r => r.WeightedScore)));
    }

    /// <summary>
    /// Re-judges every record matching <paramref name="query"/>; <paramref name="contextFor"/> rebuilds the context
    /// that applied when each action happened. This is the hook for post-game verdicts.
    /// </summary>
    public JudgmentReport EvaluateLog(ActionLog log, ActionQuery query, Func<ActionRecord, TContext> contextFor)
    {
        var all = new List<JudgmentResult>();
        foreach (var record in log.Query(query))
            all.AddRange(Evaluate(record, log, contextFor(record)).Results);
        return all.Count == 0 ? JudgmentReport.Empty : new JudgmentReport(all, Aggregate(all.Select(r => r.WeightedScore)));
    }

    /// <summary>Combines scores with this judge's <see cref="Aggregation"/>.</summary>
    public double Aggregate(IEnumerable<double> scores) => Aggregation switch
    {
        JudgmentAggregation.Sum => Math.Clamp(scores.Sum(), 0, 1),
        JudgmentAggregation.Max => scores.DefaultIfEmpty(0).Max(),
        JudgmentAggregation.NoisyOr => 1 - scores.Aggregate(1.0, (acc, s) => acc * (1 - Math.Clamp(s, 0, 1))),
        _ => throw new InvalidOperationException($"Unknown aggregation {Aggregation}."),
    };
}
