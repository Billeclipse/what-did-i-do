using Wdid.Core.Config;
using Wdid.Core.Judging;
using Wdid.Core.Simulation;
using Wdid.Judgment;

namespace Wdid.Core.Summary;

/// <summary>Builds a <see cref="LevelSummary"/> from an <see cref="ActionLog"/> using the generic judgment API.</summary>
public static class LevelSummaryBuilder
{
    public static LevelSummary Build(GameConfig config, ActionLog log, long endTick) => Build(config, log, 0, endTick);

    /// <summary>
    /// The summary of one part of the log — a stay in a layer: only records from <paramref name="fromTick"/> to
    /// <paramref name="endTick"/> count, and times are measured from <paramref name="fromTick"/>. <paramref name="config"/>
    /// must be the config that part was played with (the layer's), or the re-judgement uses the wrong weights.
    /// </summary>
    public static LevelSummary Build(GameConfig config, ActionLog log, long fromTick, long endTick)
    {
        var tickSeconds = config.Balance.Simulation.TickSeconds;
        var window = new ActionQuery { FromTick = fromTick, ToTick = endTick };
        var anomalies = log.Query(window with { ActorId = ActorIds.World, ActionType = ActionTypes.Anomaly });
        var noticed = log.Query(window with { ActionType = ActionTypes.AnomalyNoticed })
            .GroupBy(r => r.Get("anomalyId") ?? "")
            .ToDictionary(g => g.Key, g => g.Select(r => r.ActorId).Distinct().Count());

        // An act that was normal for the role worn (score 0) only counts if someone who knew the disguise noticed it, and
        // then at the weight that NPC judged it by.
        var highlights = anomalies.Select(r => new AnomalyHighlight(r.Tick, r.Tags.FirstOrDefault() ?? "?", r.Get("reason") ?? "",
                r.GetNumber("score") > 0 ? r.GetNumber("score") : r.GetNumber("plainScore"),
                noticed.GetValueOrDefault(r.Get("anomalyId") ?? "")))
            .Where(h => h.Score > 0 || h.NoticedBy > 0)
            .ToList();
        // "Strangest" prefers what people actually noticed; an unseen act is only a candidate when nothing was noticed.
        var ranked = highlights.OrderByDescending(h => h.NoticedBy > 0).ThenByDescending(h => h.Score).ThenBy(h => h.Tick).ToList();

        var judge = DreamJudge.Create(config.Norms);
        var fallback = config.Mission.Steps[0];
        var replay = judge.EvaluateLog(log, window with { ActorId = ActorIds.Player },
            r => DreamJudge.ContextFor(r, config, fallback, id => id));

        var (hiddenTicks, timesHidden) = HiddenTime(log, window, endTick);
        var missionEnd = log.Query(window with { ActionType = ActionTypes.MissionComplete }).FirstOrDefault()?.Tick ?? endTick;

        return new LevelSummary
        {
            MissionSeconds = (missionEnd - fromTick) * (double)tickSeconds,
            Anomalies = highlights.Count,
            NoticedAnomalies = highlights.Count(h => h.NoticedBy > 0),
            Strangest = ranked.FirstOrDefault(),
            TopAnomalies = ranked.DistinctBy(h => h.Reason).Take(3).ToList(),
            AnomaliesByNorm = highlights.GroupBy(h => h.NormId).ToDictionary(g => g.Key, g => g.Count()),
            HostileEpisodes = log.Query(window with { ActionType = ActionTypes.HostileEpisode }).Count,
            DreamCollapses = log.Query(window with { ActionType = ActionTypes.DreamCollapse }).Count,
            SecondsHidden = hiddenTicks * (double)tickSeconds,
            TimesHidden = timesHidden,
            MiniGamesWon = log.Query(window with { ActionType = ActionTypes.MiniGameWon }).Count,
            MiniGamesFailed = log.Query(window with { ActionType = ActionTypes.MiniGameLost }).Count,
            RolesWorn = log.Query(window with { ActionType = ActionTypes.ChangeClothes })
                .Select(r => r.Get("to")).OfType<string>().Where(r => r.Length > 0).Distinct().ToList(),
            DutiesServed = log.Query(window with { ActionType = ActionTypes.ServeDuty }).Count,
            DutiesMissed = log.Query(window with { ActionType = ActionTypes.IgnoreDuty }).Count,
            Replay = replay,
        };
    }

    private static (long Ticks, int Times) HiddenTime(ActionLog log, ActionQuery window, long endTick)
    {
        long total = 0;
        long? since = null;
        var times = 0;
        foreach (var r in log.Query(window with { ActorId = ActorIds.Player }))
        {
            if (r.ActionType == ActionTypes.Hide && since is null)
            {
                since = r.Tick;
                times++;
            }
            else if (r.ActionType == ActionTypes.Unhide && since is { } start)
            {
                total += r.Tick - start;
                since = null;
            }
        }

        if (since is { } open) total += endTick - open;
        return (total, times);
    }
}
