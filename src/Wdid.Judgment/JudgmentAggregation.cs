namespace Wdid.Judgment;

/// <summary>
/// How a <see cref="Judge{TContext}"/> combines several weighted scores into one number.
/// Different games (or verdict types) want different semantics, so it is a choice, not hard-coded.
/// </summary>
public enum JudgmentAggregation
{
    /// <summary>Sum of weighted scores, clamped to 0..1.</summary>
    Sum,

    /// <summary>The single strongest weighted score.</summary>
    Max,

    /// <summary>1 − Π(1 − s): independent "chances" that something was strange.</summary>
    NoisyOr,
}
