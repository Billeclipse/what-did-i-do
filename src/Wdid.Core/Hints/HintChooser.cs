using Wdid.Core.Config;
using Wdid.Core.Simulation;
using Wdid.Judgment;

namespace Wdid.Core.Hints;

/// <summary>
/// Picks what the dream says about the loss that was just logged. Everything is read from the action log — what the town
/// noticed before it turned hostile, what the player did then, which hints were given — so the choice is deterministic
/// and needs no state of its own. A cause is dropped once its lines are used up, or once the player has done what its
/// first line was about.
/// </summary>
public static class HintChooser
{
    /// <summary>Acts that have a hint of their own when they are what turned the dream hostile.</summary>
    private static readonly IReadOnlyDictionary<string, string> CauseOfAct = new Dictionary<string, string>
    {
        [ActionTypes.Bend] = HintCauses.BentInHearing,
        [ActionTypes.ChangeClothes] = HintCauses.SeenChanging,
        [ActionTypes.IgnoreDuty] = HintCauses.IgnoredBell,
    };

    /// <summary>The hint for the collapse that is the log's last record: its cause and 1-based step, or null when nothing is left to say.</summary>
    public static (string Cause, int Step, string Text)? Choose(GameConfig config, ActionLog log)
    {
        if (config.Hints is not { } hints) return null;
        var records = log.Records;
        foreach (var cause in Causes(config, records))
        {
            var first = -1;
            var given = 0;
            for (var i = 0; i < records.Count; i++)
            {
                if (records[i].ActionType != ActionTypes.Hint || records[i].Get("cause") != cause) continue;
                if (given++ == 0) first = i;
            }

            var lines = hints.Causes[cause];
            if (given >= lines.Count || (given > 0 && HasLearnt(cause, records, first))) continue;
            return (cause, given + 1, lines[given]);
        }

        return null;
    }

    /// <summary>What caused this loss, most to blame first: the act that turned the town, then how the escape failed, then the rest.</summary>
    private static IEnumerable<string> Causes(GameConfig config, IReadOnlyList<ActionRecord> records)
    {
        var start = records.Count - 1; // the collapse itself
        while (start > 0 && records[start - 1].ActionType is not (ActionTypes.DreamCollapse or ActionTypes.LayerStart)) start--;
        var hostile = start;
        while (hostile < records.Count - 1 && records[hostile].ActionType != ActionTypes.HostileEpisode) hostile++;

        var acts = NoticedActs(records, start, hostile);
        if (acts.Count > 0 && CauseOfAct.TryGetValue(acts[0], out var main)) yield return main;
        if (!HidWhileHunted(records, 0)) yield return HintCauses.NeverHid;
        if (EndedWinded(records, hostile)) yield return HintCauses.OutOfBreath;
        if (records.All(r => r.ActionType != ActionTypes.ChangeClothes) && acts.Any(a => IsNormalInSomeRole(config, a))) yield return HintCauses.NeverUniform;
        foreach (var act in acts.Skip(1))
            if (CauseOfAct.TryGetValue(act, out var other)) yield return other;
    }

    /// <summary>Action types noticed in records [from, to], the one that weighed most on the town first.</summary>
    private static IReadOnlyList<string> NoticedActs(IReadOnlyList<ActionRecord> records, int from, int to)
    {
        var anomalies = new Dictionary<string, ActionRecord>();
        var weight = new Dictionary<string, double>();
        for (var i = from; i <= to; i++)
        {
            var r = records[i];
            if (r.ActionType == ActionTypes.Anomaly) anomalies[r.Get("anomalyId")!] = r;
            if (r.ActionType != ActionTypes.AnomalyNoticed || !anomalies.TryGetValue(r.Get("anomalyId")!, out var anomaly)) continue;
            var act = anomaly.Get("action")!;
            weight[act] = weight.GetValueOrDefault(act) + (Math.Max(anomaly.GetNumber("score"), anomaly.GetNumber("plainScore")) * r.GetNumber("strength"));
        }

        return weight.OrderByDescending(w => w.Value).ThenBy(w => w.Key, StringComparer.Ordinal).Select(w => w.Key).ToList();
    }

    /// <summary>The player's breath ran out during the chase and they reached no hiding place after that.</summary>
    private static bool EndedWinded(IReadOnlyList<ActionRecord> records, int hostile)
    {
        for (var i = records.Count - 1; i > hostile; i--)
        {
            if (records[i].ActionType == ActionTypes.Hide) return false;
            if (records[i].ActionType == ActionTypes.OutOfBreath) return true;
        }

        return false;
    }

    private static bool IsNormalInSomeRole(GameConfig config, string act) =>
        config.Roles?.Roles.Any(r => r.Overrides.Any(o => o.Action == act && o.Score == 0)) == true;

    /// <summary>Whether, after its first hint, the player did the thing the cause is about.</summary>
    private static bool HasLearnt(string cause, IReadOnlyList<ActionRecord> records, int after) => cause switch
    {
        HintCauses.NeverHid or HintCauses.OutOfBreath => HidWhileHunted(records, after),
        HintCauses.BentInHearing => Did(records, after, ActionTypes.Unlock) || DidUnnoticed(records, after, ActionTypes.Bend),
        HintCauses.NeverUniform => Did(records, after, ActionTypes.ChangeClothes),
        HintCauses.IgnoredBell => Did(records, after, ActionTypes.ServeDuty),
        HintCauses.SeenChanging => DidUnnoticed(records, after, ActionTypes.ChangeClothes),
        _ => false,
    };

    private static bool Did(IReadOnlyList<ActionRecord> records, int after, string act) =>
        records.Skip(after + 1).Any(r => r.ActionType == act);

    private static bool DidUnnoticed(IReadOnlyList<ActionRecord> records, int after, string act)
    {
        var noticed = records.Skip(after + 1).Where(r => r.ActionType == ActionTypes.AnomalyNoticed).Select(r => r.Get("anomalyId")).ToHashSet();
        return records.Skip(after + 1).Any(r => r.ActionType == ActionTypes.Anomaly && r.Get("action") == act && !noticed.Contains(r.Get("anomalyId")));
    }

    private static bool HidWhileHunted(IReadOnlyList<ActionRecord> records, int after)
    {
        var hunted = false;
        for (var i = 0; i < records.Count; i++)
        {
            switch (records[i].ActionType)
            {
                case ActionTypes.HostileEpisode: hunted = true; break;
                case ActionTypes.DreamCollapse or ActionTypes.LayerStart: hunted = false; break;
                case ActionTypes.Hide when hunted && i >= after: return true;
            }
        }

        return false;
    }
}
