using System.Globalization;
using Wdid.Core.Config;
using Wdid.Judgment;

namespace Wdid.Core.Judging;

/// <summary>
/// A data-driven norm (<see cref="NormConfig"/>) as a judgment rule. One generic class covers every norm;
/// new norms are pure JSON. A worn role (<see cref="DreamContext.Role"/>) may replace an entry's base score.
/// Returns at most one finding per action (the strongest matching entry), so
/// a single action is never double-counted by the same norm.
/// </summary>
public sealed class NormRule : IJudgmentRule<DreamContext>
{
    /// <summary>Payload keys put on results.</summary>
    public const string LoudnessKey = "loudness";
    public const string NoticeKey = "notice";
    public const string LossKey = "loss";

    private readonly NormConfig _norm;

    public NormRule(NormConfig norm) => _norm = norm;

    /// <inheritdoc />
    public string RuleId => _norm.Id;

    /// <inheritdoc />
    public IEnumerable<JudgmentResult> Evaluate(JudgmentInput<DreamContext> input)
    {
        var action = input.Action;
        var context = input.Context;
        var weight = context.WeightOf(_norm.Id);
        if (weight <= 0) yield break;

        JudgmentResult? best = null;
        var roleScore = context.RoleScore(_norm.Id, action); // the worn role's say, for every entry it matches
        foreach (var entry in _norm.Actions)
        {
            if (!Matches(entry, action, context)) continue;
            var score = roleScore ?? (entry.ScoreProperty is { } prop ? action.GetNumber(prop, entry.Score) : entry.Score);
            if (score <= 0) continue;
            var target = action.Get("targetName") ?? action.Get("target") ?? "something";
            var reasonText = entry.Reason.Replace("{zone}", context.Zone?.Name ?? "nowhere").Replace("{target}", target);
            var weighted = Math.Clamp(score * weight, 0, 1);
            var payload = new Dictionary<string, string>
            {
                [LoudnessKey] = entry.Loudness.ToString(CultureInfo.InvariantCulture),
                [NoticeKey] = entry.NoticeText.Replace("{target}", target),
            };
            if (entry.LossText is { } loss) payload[LossKey] = loss.Replace("{zone}", context.Zone?.Name ?? "nowhere").Replace("{target}", target);
            var result = new JudgmentResult(_norm.Id, score, weight,
                $"{reasonText} (×{weighted.ToString("0.0#", CultureInfo.InvariantCulture)})", action.Tick, Array.Empty<string>(), payload);
            if (best is null || result.WeightedScore > best.WeightedScore) best = result;
        }

        if (best is not null) yield return best;
    }

    private static bool Matches(NormActionConfig entry, ActionRecord action, DreamContext context) =>
        entry.Action == action.ActionType &&
        entry.RequiredTags.All(action.HasTag) &&
        !entry.ExcludedTags.Any(action.HasTag) &&
        entry.RequiredZoneTags.All(context.ZoneHas);
}
