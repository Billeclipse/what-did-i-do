using Wdid.Core.Events;
using Wdid.Core.Judging;
using Wdid.Core.Simulation;
using Wdid.Judgment;

namespace Wdid.Core.Systems;

/// <summary>
/// Judges every player action recorded this tick against the norms of the current context (mission step × zone).
/// Each finding becomes an <see cref="Anomaly"/>; whether it matters is decided by perception. Actions recorded by later
/// systems (hiding, the hand-over…) are judged on the spot by <see cref="WorldContext.RecordPlayerAction"/>, so the live
/// judgement always equals a replay of the log. While the player wears a role every act is judged twice: as the role
/// makes it look (what everyone goes by) and as the player's own (what anyone who saw them change goes by).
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
        if (context.Role is null) return report.Results.Select(r => Commit(ctx, action, r, r.WeightedScore, plainScore: null)).ToList();

        // Pair each norm's finding in the role with its finding without it (either may be missing: 0).
        var plain = ctx.Judge.Evaluate(action, ctx.Log, context with { Role = null });
        var anomalies = new List<Anomaly>();
        foreach (var own in plain.Results)
        {
            var worn = report.Results.FirstOrDefault(r => r.RuleId == own.RuleId);
            anomalies.Add(Commit(ctx, action, worn ?? own, worn?.WeightedScore ?? 0, own.WeightedScore));
        }

        foreach (var worn in report.Results.Where(r => plain.Results.All(own => own.RuleId != r.RuleId)))
            anomalies.Add(Commit(ctx, action, worn, worn.WeightedScore, 0));
        return anomalies;
    }

    private static Anomaly Commit(WorldContext ctx, ActionRecord action, JudgmentResult result, double score, double? plainScore)
    {
        var loudness = double.TryParse(result.Get(NormRule.LoudnessKey), System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var l) ? l : 0;
        var anomaly = new Anomaly(ctx.State.NextAnomalyId++, ctx.Tick, result.RuleId, action.ActionType, score,
            loudness, result.Reason, result.Get(NormRule.NoticeKey) ?? result.Reason,
            new Geometry.Vec2(action.Position.X, action.Position.Y), action.ZoneId)
        {
            PlainScore = plainScore,
            SeenThroughCover = action.HasTag(WellKnownTags.ThroughCover),
            Role = action.Get("role"),
            AlwaysPerceivedBy = action.Get(RoleDuties.RequesterKey),
            NoticedByStaff = action.HasTag(WellKnownTags.StaffNotice),
        };
        ctx.Frame.Anomalies.Add(anomaly);
        var properties = new Dictionary<string, string>
        {
            ["anomalyId"] = anomaly.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["score"] = WorldContext.Num(anomaly.Score),
            ["reason"] = anomaly.Reason,
            ["action"] = action.ActionType,
        };
        if (plainScore is { } own)
        {
            properties["plainScore"] = WorldContext.Num(own);
            properties["role"] = action.Get("role") ?? "";
        }

        if (result.Get(NormRule.LossKey) is { } loss) properties["loss"] = loss;
        ctx.RecordWorld(ActionTypes.Anomaly, tags: new[] { result.RuleId }, properties: properties);
        ctx.Events.Publish(new AnomalyCommitted(ctx.Tick, anomaly));
        return anomaly;
    }
}
