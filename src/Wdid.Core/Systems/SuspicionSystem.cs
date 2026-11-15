using System.Globalization;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Judging;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Turns perceived anomalies into per-NPC suspicion (anomaly × perception × alertness × gain), lets suspicion fade
/// after a quiet period, and spreads it by gossip to NPCs who can see a suspicious neighbour. A heavy act seen clearly
/// shocks its witness (a suspicion floor) and the witness alarms the NPCs around it, so one blatant act is felt at once.
/// Anomalies nobody perceives change nothing.
/// </summary>
public sealed class SuspicionSystem : IWorldSystem
{
    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        var cfg = ctx.Balance.Suspicion;
        foreach (var npc in ctx.State.Npcs)
        {
            npc.QuietSeconds += ctx.Dt;
            npc.Wariness = MathF.Max(0, npc.Wariness - (cfg.WarinessDecayPerSecond * ctx.Dt));
        }

        foreach (var anomaly in ctx.Frame.Anomalies) Perceive(ctx, anomaly);
        ctx.Frame.AnomaliesPerceived = true;
        Gossip(ctx);
        foreach (var npc in ctx.State.Npcs)
        {
            if (npc.QuietSeconds < cfg.DecayDelaySeconds) continue;
            var rate = cfg.DecayPerSecond * (npc.Mood == NpcMood.Searching ? cfg.SearchingDecayMultiplier : 1f);
            npc.Suspicion = MathF.Max(0, npc.Suspicion - (rate * ctx.Dt));
        }
    }

    /// <summary>How strongly an NPC perceives an anomaly: sight (if it sees the player) or hearing (if loud enough).</summary>
    public static (float Strength, bool Heard) PerceptionOf(WorldContext ctx, NpcState npc, Anomaly anomaly)
    {
        var seen = ctx.Frame.SightOfPlayer.TryGetValue(npc.Id, out var s) ? s : 0f;
        var p = ctx.Balance.Perception;
        var radius = p.HearingRadius * (float)anomaly.Loudness;
        var heard = 0f;
        if (radius > 0)
        {
            var distance = Vec2.Distance(npc.Position, anomaly.Position);
            if (distance <= radius) heard = p.HearingStrength * (float)anomaly.Loudness * (1f - (distance / radius));
        }

        return seen >= heard ? (seen, false) : (heard, true);
    }

    /// <summary>Lets every NPC perceive one anomaly (adds suspicion, records and publishes who noticed).</summary>
    public static void Perceive(WorldContext ctx, Anomaly anomaly)
    {
        var cfg = ctx.Balance.Suspicion;
        List<NpcState>? shocked = null;
        foreach (var npc in ctx.State.Npcs)
        {
            var config = ctx.Lookup.Npcs[npc.Id];
            if (config.Contact) continue;
            var (strength, heard) = PerceptionOf(ctx, npc, anomaly);
            if (strength <= 0) continue;
            var repeat = 1f + MathF.Min(cfg.RepeatBonusMax, npc.Wariness * cfg.RepeatBonusPerNotice);
            var before = npc.Suspicion;
            npc.Suspicion = Math.Clamp(npc.Suspicion + ((float)anomaly.Score * strength * config.Alertness * cfg.Gain * repeat), 0f, 1f);
            var shock = Shocks(cfg, anomaly, strength, heard);
            if (shock)
            {
                npc.Suspicion = MathF.Max(npc.Suspicion, cfg.ShockSuspicion);
                (shocked ??= new List<NpcState>()).Add(npc);
            }

            var continuing = npc.LastNoticedAction == anomaly.ActionType && ctx.Tick - npc.LastNoticedTick <= (ctx.SampleTicks * 3) / 2;
            if (!continuing) npc.Wariness += 1f; // a new strange act, not the next sample of the same one
            npc.LastNoticedAction = anomaly.ActionType;
            npc.LastNoticedTick = ctx.Tick;
            npc.QuietSeconds = 0;
            if (heard || npc.LastKnownPlayerPosition is null) npc.LastKnownPlayerPosition = anomaly.Position;
            ctx.RecordWorld(ActionTypes.AnomalyNoticed, npc.Id, new Dictionary<string, string>
            {
                ["anomalyId"] = anomaly.Id.ToString(CultureInfo.InvariantCulture),
                ["strength"] = WorldContext.Num(strength),
                ["heard"] = heard ? "true" : "false",
            });
            ctx.Events.Publish(new AnomalyNoticed(ctx.Tick, npc.Id, anomaly, strength, heard,
                npc.Suspicion - before, Vec2.Distance(npc.Position, anomaly.Position), repeat, npc.Suspicion, shock));
        }

        // After everyone has reacted for themselves, so an alarm never changes what a direct witness gained.
        if (shocked is null || cfg.AlertRadius <= 0) return;
        foreach (var witness in shocked) Alarm(ctx, witness, anomaly);
    }

    /// <summary>Whether perceiving <paramref name="anomaly"/> this way shocks the witness: a heavy act, seen (not heard) clearly.</summary>
    public static bool Shocks(SuspicionConfig cfg, Anomaly anomaly, float strength, bool heard) =>
        cfg.ShockSuspicion > 0 && !heard && anomaly.Score >= cfg.ShockMinWeight && strength >= cfg.ShockMinStrength;

    /// <summary>
    /// A shocked witness alerts the NPCs around it that have a clear line to it (they need not be looking: a gasp turns
    /// heads). Each gains a share of the witness's suspicion, never beyond the witness's own, and grows wary.
    /// </summary>
    private static void Alarm(WorldContext ctx, NpcState witness, Anomaly anomaly)
    {
        var cfg = ctx.Balance.Suspicion;
        foreach (var other in ctx.State.Npcs)
        {
            if (other == witness || ctx.Lookup.Npcs[other.Id].Contact) continue;
            if (Vec2.Distance(other.Position, witness.Position) > cfg.AlertRadius || !ctx.Sight.IsClear(other.Position, witness.Position)) continue;
            var target = MathF.Min(witness.Suspicion, other.Suspicion + (cfg.AlertShare * witness.Suspicion));
            if (target <= other.Suspicion) continue;
            var gained = target - other.Suspicion;
            other.Suspicion = target;
            other.Wariness += 1f;
            other.QuietSeconds = 0;
            other.LastKnownPlayerPosition ??= anomaly.Position;
            ctx.Events.Publish(new AlarmRaised(ctx.Tick, other.Id, witness.Id, gained, other.Suspicion));
        }
    }

    private static void Gossip(WorldContext ctx)
    {
        var cfg = ctx.Balance.Suspicion;
        var npcs = ctx.State.Npcs;
        var before = npcs.Select(n => n.Suspicion).ToArray();
        for (var i = 0; i < npcs.Count; i++)
        {
            var receiver = npcs[i];
            if (ctx.Lookup.Npcs[receiver.Id].Contact) continue;
            var gained = 0f;
            var from = -1;
            for (var j = 0; j < npcs.Count; j++)
            {
                var ceiling = before[j] * cfg.GossipCeiling;
                if (i == j || before[j] < cfg.GossipMinSuspicion || ceiling <= before[i]) continue;
                var source = npcs[j];
                if (Vec2.Distance(receiver.Position, source.Position) > cfg.GossipRadius) continue;
                if (PerceptionSystem.VisionStrength(ctx, receiver.Position, receiver.Facing, source.Position) <= 0) continue;
                var boost = source.Mood is NpcMood.Suspicious or NpcMood.Hostile ? cfg.SuspiciousGossipBoost : 1f;
                var amount = (ceiling - before[i]) * cfg.GossipRatePerSecond * boost * ctx.Dt;
                if (amount <= gained) continue;
                gained = amount;
                from = j;
            }

            var old = receiver.Suspicion;
            receiver.Suspicion = Math.Clamp(receiver.Suspicion + gained, 0f, 1f);
            if (ctx.Diagnostics && from >= 0 && receiver.Suspicion > old)
                ctx.Events.Publish(new GossipSpread(ctx.Tick, receiver.Id, npcs[from].Id, receiver.Suspicion - old));
        }
    }
}
