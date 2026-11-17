namespace Wdid.Judgment;

/// <summary>
/// A judged stretch of play in words: the tier its score fell into, the score, and the report behind it (so the game can
/// say why).
/// </summary>
/// <param name="Tier">The tier of the scale the score fell into.</param>
/// <param name="Score">The judged score, 0..1 (higher = worse).</param>
/// <param name="Report">The findings the score was aggregated from.</param>
public sealed record Verdict(VerdictTier Tier, double Score, JudgmentReport Report);
