using Wdid.Core.Config;
using Wdid.Core.Simulation;
using Wdid.Judgment;

namespace Wdid.Core.Hints;

/// <summary>
/// Picks what the dream says about the loss that was just logged: what turned it, and one hint. Everything is read from the action log — what the town
/// noticed before it turned hostile, what the player did then, which hints were given — so the choice is deterministic
/// and needs no state of its own. A cause is dropped once its lines are used up, or once the player has done what its
/// first line was about; when that leaves nothing, the plain rule of what is most to blame is said again.
/// </summary>
public static class HintChooser
{
    /// <summary>Acts that have a hint of their own when they are what turned the dream hostile.</summary>
    private static readonly IReadOnlyDictionary<string, string> CauseOfAct = new Dictionary<string, string>
    {
        [ActionTypes.Bend] = HintCauses.BentInHearing,
        [ActionTypes.ChangeClothes] = HintCauses.SeenChanging,
        [ActionTypes.IgnoreDuty] = HintCauses.IgnoredBell,
        [ActionTypes.DodgeFare] = HintCauses.NoTicket,
        [ActionTypes.CutQueue] = HintCauses.CutQueue,
        [ActionTypes.OutOfRoleZone] = HintCauses.WrongUniform,
    };

    /// <summary>The hint for the collapse that is the log's last record: its cause and 1-based step, or null without hint data.</summary>
    public static (string Cause, int Step, string Text)? Choose(GameConfig config, ActionLog log)
    {
        if (config.Hints is not { } hints) return null;
        var records = log.Records;
        var causes = Causes(config, records).Where(hints.Causes.ContainsKey).ToList();
        foreach (var cause in causes)
        {
            var first = -1;
            var given = 0;
            for (var i = 0; i < records.Count; i++)
            {
                if (records[i].ActionType != ActionTypes.Hint || records[i].Get("cause") != cause) continue;
                if (given++ == 0) first = i;
            }

            var lines = hints.Causes[cause];
            if (given >= lines.Count || (given > 0 && HasLearnt(config, cause, records, first))) continue;
            return (cause, given + 1, lines[given]);
        }

        if (!hints.Causes.ContainsKey(HintCauses.Watched)) return null; // data from before every loss had a hint
        var again = hints.Causes[causes[0]];
        return (causes[0], again.Count, again[^1]);
    }

    /// <summary>What turned the dream before that collapse, in plain words (the act's <c>lossText</c>), or null when the data has none.</summary>
    public static string? WhatTurned(GameConfig config, ActionLog log)
    {
        var (from, hostile) = LastEpisode(log.Records);
        var acts = NoticedActs(log.Records, from, hostile);
        return acts.Count > 0 ? acts[0].Loss : config.Hints?.NothingNoticed;
    }

    /// <summary>
    /// The hostile episode the last collapse ended (the collapse itself without one), and where what led to it begins:
    /// after the episode, collapse or layer change before it.
    /// </summary>
    private static (int From, int Hostile) LastEpisode(IReadOnlyList<ActionRecord> records)
    {
        static bool Ends(ActionRecord r) => r.ActionType is ActionTypes.DreamCollapse or ActionTypes.LayerStart;
        var end = records.Count - 1;
        var hostile = end;
        while (hostile > 0 && records[hostile].ActionType != ActionTypes.HostileEpisode && !Ends(records[hostile - 1])) hostile--;
        if (records[hostile].ActionType != ActionTypes.HostileEpisode) return (hostile, end);
        var from = hostile;
        while (from > 0 && records[from - 1].ActionType != ActionTypes.HostileEpisode && !Ends(records[from - 1])) from--;
        return (from, hostile);
    }

    /// <summary>What caused this loss, most to blame first: the act that turned the town, then how the escape failed, then the rest.</summary>
    private static IEnumerable<string> Causes(GameConfig config, IReadOnlyList<ActionRecord> records)
    {
        var (from, hostile) = LastEpisode(records);
        var acts = NoticedActs(records, from, hostile);
        var fits = config.Hints!.FitsLoss;
        if (acts.Count > 0 && CauseOfAct.TryGetValue(acts[0].Act, out var main)) yield return main;
        if (!HidWhileHunted(records, 0)) yield return HintCauses.NeverHid;
        if (EndedWinded(records, hostile)) yield return HintCauses.OutOfBreath;
        if (records.All(r => r.ActionType != ActionTypes.ChangeClothes) && acts.Take(fits ? 1 : acts.Count).Any(a => IsNormalInSomeRole(config, a.Act, fits ? records[a.Did] : null))) yield return HintCauses.NeverUniform;
        foreach (var act in fits ? acts.Take(0) : acts.Skip(1))
            if (CauseOfAct.TryGetValue(act.Act, out var other)) yield return other;
        yield return HintCauses.Watched;
    }

    /// <summary>Acts noticed in records [from, to] and what a loss through them is called, the one that weighed most on the town first.</summary>
    private static IReadOnlyList<(string Act, string? Loss, int Did)> NoticedActs(IReadOnlyList<ActionRecord> records, int from, int to)
    {
        var anomalies = new Dictionary<string, (string Act, ActionRecord Record, int Index)>();
        var weight = new Dictionary<string, (double Sum, string? Loss, int Did)>();
        for (var i = from; i <= to; i++)
        {
            var r = records[i];
            if (r.ActionType == ActionTypes.Anomaly) anomalies[r.Get("anomalyId")!] = (JumpedTheGate(records, i) ? ActionTypes.DodgeFare : r.Get("action")!, r, i);
            if (r.ActionType != ActionTypes.AnomalyNoticed || !anomalies.TryGetValue(r.Get("anomalyId")!, out var anomaly)) continue;
            var score = Math.Max(anomaly.Record.GetNumber("score"), anomaly.Record.GetNumber("plainScore"));
            weight[anomaly.Act] = (weight.GetValueOrDefault(anomaly.Act).Sum + (score * r.GetNumber("strength")), anomaly.Record.Get("loss"), DoneAt(records, anomaly.Index));
        }

        return weight.OrderByDescending(w => w.Value.Sum).ThenBy(w => w.Key, StringComparer.Ordinal).Select(w => (w.Key, w.Value.Loss, w.Value.Did)).ToList();
    }

    /// <summary>The record of the act itself that the anomaly at <paramref name="index"/> was judged from (the anomaly if there is none).</summary>
    private static int DoneAt(IReadOnlyList<ActionRecord> records, int index)
    {
        for (var i = index - 1; i >= 0 && records[i].Tick == records[index].Tick; i--)
            if (records[i].ActionType == records[index].Get("action")) return i;
        return index;
    }

    /// <summary>Whether the anomaly at <paramref name="index"/> is a jump over the ticket barrier: the same act as slipping through the gate.</summary>
    private static bool JumpedTheGate(IReadOnlyList<ActionRecord> records, int index)
    {
        if (records[index].Get("action") != ActionTypes.Jump) return false;
        for (var i = index - 1; i >= 0 && records[i].Tick == records[index].Tick; i--)
            if (records[i].ActionType == ActionTypes.Jump) return records[i].HasTag(WellKnownTags.OverBarrier);
        return false;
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

    /// <summary>Whether some role makes the act normal; with <paramref name="done"/>, that very act: where it was done and how.</summary>
    private static bool IsNormalInSomeRole(GameConfig config, string act, ActionRecord? done) =>
        config.Roles?.Roles.Any(r => r.Overrides.Any(o => o.Action == act && o.Score == 0 && (done is null || (
            r.HomeZones.Contains(done.ZoneId ?? "") && (o.Zones.Count == 0 || o.Zones.Contains(done.ZoneId ?? "")) &&
            o.RequiredTags.All(done.HasTag) && !o.ExcludedTags.Any(done.HasTag))))) == true;

    /// <summary>Whether, after its first hint, the player did the thing the cause is about.</summary>
    private static bool HasLearnt(GameConfig config, string cause, IReadOnlyList<ActionRecord> records, int after) => cause switch
    {
        HintCauses.NeverHid or HintCauses.OutOfBreath => HidWhileHunted(records, after),
        HintCauses.BentInHearing => Did(records, after, ActionTypes.Unlock) || DidUnnoticed(records, after, ActionTypes.Bend),
        HintCauses.NeverUniform or HintCauses.WrongUniform => Did(records, after, ActionTypes.ChangeClothes),
        HintCauses.IgnoredBell => Did(records, after, ActionTypes.ServeDuty),
        HintCauses.SeenChanging => DidUnnoticed(records, after, ActionTypes.ChangeClothes),
        HintCauses.NoTicket => Did(records, after, ActionTypes.ShowTicket),
        HintCauses.CutQueue => config.Level.Props.Any(p => p.ImpatientAction == ActionTypes.CutQueue && WaitedTheirTurn(records, after, p.Interaction)),
        _ => false,
    };

    private static bool Did(IReadOnlyList<ActionRecord> records, int after, string act) =>
        records.Skip(after + 1).Any(r => r.ActionType == act);

    /// <summary>Used the prop more often than they pushed in, so at least once they waited.</summary>
    private static bool WaitedTheirTurn(IReadOnlyList<ActionRecord> records, int after, string? use) =>
        records.Skip(after + 1).Count(r => r.ActionType == use) > records.Skip(after + 1).Count(r => r.ActionType == ActionTypes.CutQueue);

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
