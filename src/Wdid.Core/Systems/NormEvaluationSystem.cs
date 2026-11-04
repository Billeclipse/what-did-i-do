using Wdid.Core.Events;
using Wdid.Core.Judging;
using Wdid.Core.Simulation;
using Wdid.Judgment;

namespace Wdid.Core.Systems;

/// <summary>
/// Judges every player action recorded this tick against the norms of the current context (mission step × zone).
/// Each finding becomes an <see cref="Anomaly"/>; whether it matters is decided later by perception.
/// </summary>
public sealed class NormEvaluationSystem : IWorldSystem
{
    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        foreach (var action in ctx.Frame.NewActions)
        {
            var context = DreamJudge.ContextFor(action, ctx.Config, ctx.CurrentStep, ctx.Lookup.NameOf);
            var report = ctx.Judge.Evaluate(action, ctx.Log, context);
            foreach (var result in report.Results) Commit(ctx, action, result);
        }
    }

    private static void Commit(WorldContext ctx, ActionRecord action, JudgmentResult result)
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
    }
}
