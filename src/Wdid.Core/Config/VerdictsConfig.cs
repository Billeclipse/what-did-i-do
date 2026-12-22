using Wdid.Judgment;

namespace Wdid.Core.Config;

/// <summary>
/// How the dream judges a finished stay in a layer (<c>verdicts.json</c>): rules that score records of that stay's action
/// log, how the scores add up, and the tiers the total is put into words with. Optional: data without the file has no
/// verdicts (and nothing carries from layer to layer).
/// </summary>
public sealed record VerdictsConfig
{
    /// <summary>How the rule scores of a stay combine into its total (0..1).</summary>
    public required JudgmentAggregation Aggregation { get; init; }
    public required IReadOnlyList<VerdictRuleConfig> Rules { get; init; }

    /// <summary>Mildest first; every tier but the last needs <c>below</c>.</summary>
    public required IReadOnlyList<VerdictTierConfig> Tiers { get; init; }
}
