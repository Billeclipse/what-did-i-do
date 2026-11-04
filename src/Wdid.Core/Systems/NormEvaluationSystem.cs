using Wdid.Core.Events;
using Wdid.Core.Judging;
using Wdid.Core.Simulation;
using Wdid.Judgment;

namespace Wdid.Core.Systems;

/// <summary>
/// Judges every player action recorded this tick against the norms of the current context (mission step × zone).
/// Each finding becomes an <see cref="Anomaly"/>; whether it matters is decided by perception. Actions recorded by later
/// systems (hiding, the hand-over…) are judged on the spot by <see cref="WorldContext.RecordPlayerAction"/>, so the live
/// judgement always equals a replay of the log.
/// </summary>
public sealed class NormEvaluationSystem : IWorldSystem
{
    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        foreach (var action in ctx.Frame.NewActions.ToArray()) Judge(ctx, action);
        ctx.Frame.NormsEvaluated = true;
    }

    /// <summary>Judges one action now and returns (and commits) the resulting anomalies.</summary>
    public static IReadOnlyList<Anomaly> Judge(WorldContext ctx, ActionRecord action)
    {
        var context = DreamJudge.ContextFor(action, ctx.Config, ctx.CurrentStep, ctx.Lookup.NameOf);
        var report = ctx.Judge.Evaluate(action, ctx.Log, context);
        return report.Results.Select(r => Commit(ctx, action, r)).ToList();
    }

    private static Anomaly Commit(WorldContext ctx, ActionRecord action, JudgmentResult result)
    {
        var loudness = double.TryParse(result.Get(NormRule.LoudnessKey), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var l) ? l : 0;
        var anomaly = new Anomaly(ctx.State.NextAnomalyId++, ctx.Tick, result.RuleId, action.ActionType, result.WeightedScore,
            loudness, result.Reason, result.Get(NormRule.NoticeKey) ?? result.Reason,
            new Geometry.Vec2(action.Position.X, action.Position.Y), action.ZoneId);
        ctx.Frame.Anomalies.Add(anomaly);
        ctx.RecordWorld(ActionTypes.Anomaly, tags: new[] { result.RuleId }, properties: new Dictionary<string, string>
        {
            ["anomalyId"] = anomaly.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["score"] = WorldContext.Num(anomaly.Score),
            ["reason"] = anomaly.Reason,
            ["action"] = action.ActionType,
        });
        ctx.Events.Publish(new AnomalyCommitted(ctx.Tick, anomaly));
        return anomaly;
    }
}
