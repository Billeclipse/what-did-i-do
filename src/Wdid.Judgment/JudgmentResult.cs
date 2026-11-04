namespace Wdid.Judgment;

/// <summary>
/// The verdict of one rule about one action: how strange/bad it was (0..1), how much the rule matters, and why.
/// The reason is human-readable so results can be shown to the player directly.
/// </summary>
/// <param name="RuleId">Id of the rule that produced it.</param>
/// <param name="Score">Raw score 0..1.</param>
/// <param name="Weight">Multiplier from the context (how much this rule matters right now).</param>
/// <param name="Reason">Human-readable explanation.</param>
/// <param name="Tick">Tick of the judged action.</param>
/// <param name="Tags">Extra tags the game can use for filtering.</param>
/// <param name="Data">Free-form key/value payload the rule wants to pass to the game (e.g. loudness).</param>
public sealed record JudgmentResult(string RuleId, double Score, double Weight, string Reason, long Tick, IReadOnlyList<string> Tags,
    IReadOnlyDictionary<string, string>? Data = null)
{
    /// <summary>Score × weight, clamped to 0..1. This is the number games normally act on.</summary>
    public double WeightedScore => Math.Clamp(Score * Weight, 0, 1);

    /// <summary>Reads a payload value, or null.</summary>
    public string? Get(string key) => Data is not null && Data.TryGetValue(key, out var v) ? v : null;

    /// <summary>Convenience factory without tags.</summary>
    public static JudgmentResult Of(string ruleId, double score, double weight, string reason, long tick) =>
        new(ruleId, score, weight, reason, tick, Array.Empty<string>());
}
