using Wdid.Core.Config;
using Wdid.Judgment;

namespace Wdid.Core.Judging;

/// <summary>
/// The dream's verdict on a stretch of play: the configured verdict rules run over that stretch of the action log with
/// the generic judgment module (<see cref="Judge{TContext}.EvaluateLog"/>), and the total put into words by the
/// configured scale. Everything game-specific here is data; this class only connects the config to the module.
/// </summary>
public static class DreamVerdict
{
    /// <summary>The verdict scale of the data, or null when it has no <c>verdicts.json</c>.</summary>
    public static VerdictScale? Scale(GameConfig config) =>
        config.Verdicts is { } v ? new VerdictScale(v.Tiers.Select(t => new VerdictTier(t.Id, t.Below, t.Title, t.Text))) : null;

    /// <summary>The verdict rules as a judge over log windows, or null when the data has no verdicts.</summary>
    public static Judge<VerdictWindow>? Judge(GameConfig config) =>
        config.Verdicts is { } v
            ? new Judge<VerdictWindow>(v.Rules.Select(r => new ActionMatchRule<VerdictWindow>(r.Id, r.Action, r.Score, r.Reason, r.Tag, r.ScoreProperty)), v.Aggregation)
            : null;

    /// <summary>The verdict on the records from <paramref name="fromTick"/> to <paramref name="toTick"/>, or null without verdict data.</summary>
    public static Verdict? ForWindow(GameConfig config, ActionLog log, long fromTick, long toTick)
    {
        if (Judge(config) is not { } judge || Scale(config) is not { } scale) return null;
        var window = new VerdictWindow(fromTick, toTick);
        return scale.Of(judge.EvaluateLog(log, new ActionQuery { FromTick = fromTick, ToTick = toTick }, _ => window));
    }
}
