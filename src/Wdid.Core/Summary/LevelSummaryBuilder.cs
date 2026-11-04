using Wdid.Core.Config;
using Wdid.Core.Judging;
using Wdid.Core.Simulation;
using Wdid.Judgment;

namespace Wdid.Core.Summary;

/// <summary>Builds a <see cref="LevelSummary"/> from an <see cref="ActionLog"/> using the generic judgment API.</summary>
public static class LevelSummaryBuilder
{
    public static LevelSummary Build(GameConfig config, ActionLog log, long endTick)
    {
        var tickSeconds = config.Balance.Simulation.TickSeconds;
        var anomalies = log.Query(new ActionQuery { ActorId = ActorIds.World, ActionType = ActionTypes.Anomaly });
        var noticed = log.Query(new ActionQuery { ActionType = ActionTypes.AnomalyNoticed })
            .GroupBy(r => r.Get("anomalyId") ?? "")
            .ToDictionary(g => g.Key, g => g.Select(r => r.ActorId).Distinct().Count());

        var highlights = anomalies.Select(r => new AnomalyHighlight(r.Tick, r.Tags.FirstOrDefault() ?? "?", r.Get("reason") ?? "",
                r.GetNumber("score"), noticed.GetValueOrDefault(r.Get("anomalyId") ?? "")))
            .ToList();
        // "Strangest" prefers what people actually noticed; an unseen act is only a candidate when nothing was noticed.
        var ranked = highlights.OrderByDescending(h => h.NoticedBy > 0).ThenByDescending(h => h.Score).ThenBy(h => h.Tick).ToList();

        var judge = DreamJudge.Create(config.Norms);
        var fallback = config.Mission.Steps[0];
        var replay = judge.EvaluateLog(log, new ActionQuery { ActorId = ActorIds.Player },
            r => DreamJudge.ContextFor(r, config, fallback, id => id));

        var (hiddenTicks, timesHidden) = HiddenTime(log, endTick);
        var missionEnd = log.Query(new ActionQuery { ActionType = ActionTypes.MissionComplete }).FirstOrDefault()?.Tick ?? endTick;

        return new LevelSummary
        {
            MissionSeconds = missionEnd * (double)tickSeconds,
            Anomalies = highlights.Count,
            NoticedAnomalies = highlights.Count(h => h.NoticedBy > 0),
            Strangest = ranked.FirstOrDefault(),
            TopAnomalies = ranked.DistinctBy(h => h.Reason).Take(3).ToList(),
            AnomaliesByNorm = highlights.GroupBy(h => h.NormId).ToDictionary(g => g.Key, g => g.Count()),
            HostileEpisodes = log.Query(new ActionQuery { ActionType = ActionTypes.HostileEpisode }).Count,
            DreamCollapses = log.Query(new ActionQuery { ActionType = ActionTypes.DreamCollapse }).Count,
            SecondsHidden = hiddenTicks * (double)tickSeconds,
            TimesHidden = timesHidden,
            MiniGamesWon = log.Query(new ActionQuery { ActionType = ActionTypes.MiniGameWon }).Count,
            MiniGamesFailed = log.Query(new ActionQuery { ActionType = ActionTypes.MiniGameLost }).Count,
            Replay = replay,
        };
    }

    private static (long Ticks, int Times) HiddenTime(ActionLog log, long endTick)
    {
        long total = 0;
        long? since = null;
        var times = 0;
        foreach (var r in log.Query(new ActionQuery { ActorId = ActorIds.Player }))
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
