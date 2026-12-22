namespace Wdid.Judgment;

/// <summary>
/// The simplest rule there is, configured by plain values so games can keep it in data: every record of one action type
/// (optionally carrying a tag) scores a fixed amount, or that amount times a numeric property of the record. Verdicts
/// over a whole log are mostly this — "each time X happened counts so much".
/// </summary>
/// <typeparam name="TContext">Game-specific context (not used by this rule).</typeparam>
public sealed class ActionMatchRule<TContext> : IJudgmentRule<TContext>
{
    private readonly string _actionType;
    private readonly double _score;
    private readonly string _reason;
    private readonly string? _requiredTag;
    private readonly string? _scoreProperty;

    /// <param name="ruleId">Stable id of the rule.</param>
    /// <param name="actionType">The action type a record must have.</param>
    /// <param name="score">Score per matching record (or the factor on <paramref name="scoreProperty"/>).</param>
    /// <param name="reason">Human-readable explanation put on every result.</param>
    /// <param name="requiredTag">If set, only records carrying this tag match.</param>
    /// <param name="scoreProperty">If set, the score is <paramref name="score"/> × this numeric property of the record (missing = 0).</param>
    public ActionMatchRule(string ruleId, string actionType, double score, string reason, string? requiredTag = null, string? scoreProperty = null)
    {
        RuleId = ruleId;
        _actionType = actionType;
        _score = score;
        _reason = reason;
        _requiredTag = requiredTag;
        _scoreProperty = scoreProperty;
    }

    /// <inheritdoc />
    public string RuleId { get; }

    /// <inheritdoc />
    public IEnumerable<JudgmentResult> Evaluate(JudgmentInput<TContext> input)
    {
        var action = input.Action;
        if (action.ActionType != _actionType) yield break;
        if (_requiredTag is not null && !action.HasTag(_requiredTag)) yield break;
        var score = _scoreProperty is null ? _score : _score * action.GetNumber(_scoreProperty);
        if (score <= 0) yield break;
        yield return JudgmentResult.Of(RuleId, score, 1, _reason, action.Tick);
    }
}
