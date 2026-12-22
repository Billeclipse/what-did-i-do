namespace Wdid.Judgment;

/// <summary>
/// One rule of judgment ("don't run in a quiet café", "don't take what isn't yours").
/// A rule evaluates the current action and may look back over the history window, so single-action
/// and pattern rules share one interface.
/// </summary>
/// <typeparam name="TContext">Game-specific context.</typeparam>
public interface IJudgmentRule<TContext>
{
    /// <summary>Stable id (used in results and config).</summary>
    string RuleId { get; }

    /// <summary>Returns zero or more findings. Return nothing when the action is fine.</summary>
    IEnumerable<JudgmentResult> Evaluate(JudgmentInput<TContext> input);
}
