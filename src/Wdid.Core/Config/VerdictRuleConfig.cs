namespace Wdid.Core.Config;

/// <summary>One verdict rule: every log record of an action type (optionally with a tag) scores a fixed amount.</summary>
public sealed record VerdictRuleConfig
{
    public required string Id { get; init; }

    /// <summary>Action type of the log records that count (see <c>ActionTypes</c>), e.g. "hostile_episode".</summary>
    public required string Action { get; init; }

    /// <summary>Score per record (the stay's total is 0..1).</summary>
    public required double Score { get; init; }

    /// <summary>Shown as the reason, e.g. "The dream turned on you".</summary>
    public required string Reason { get; init; }

    /// <summary>Only records carrying this tag count.</summary>
    public string? Tag { get; init; }

    /// <summary>If set, each record scores <see cref="Score"/> × this numeric property of the record.</summary>
    public string? ScoreProperty { get; init; }
}
