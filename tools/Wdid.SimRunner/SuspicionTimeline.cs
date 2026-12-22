using System.Globalization;
using Wdid.Core.Events;
using Wdid.Core.Judging;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.SimRunner;

/// <summary>
/// The <c>--timeline</c> report: per NPC, every perceived act (what, weight, distance, perception strength, repeat bonus,
/// gain), the decay and gossip between acts, peak suspicion against the thresholds and every state change; then one row per
/// act with its witnesses. Built to answer "why did this run (not) turn hostile?". Consecutive samples of one continuous
/// act (running, standing on a table…) are merged into one line.
/// </summary>
internal sealed class SuspicionTimeline
{
    private readonly World _world;
    private readonly Dictionary<string, NpcTrack> _npcs = new();
    private readonly List<ActRow> _acts = new();
    private readonly Dictionary<long, ActRow> _actsByAnomaly = new();

    public SuspicionTimeline(World world)
    {
        _world = world;
        foreach (var npc in world.State.Everyone) _npcs[npc.Id] = new NpcTrack(npc.Id);
    }

    /// <summary>
    /// Another layer is another town (other Projections, other thresholds): the account starts over, so what is printed
    /// at the end is the last layer the run stayed in.
    /// </summary>
    public void OnLayerChanged()
    {
        _npcs.Clear();
        _acts.Clear();
        _actsByAnomaly.Clear();
        foreach (var npc in _world.State.Everyone) _npcs[npc.Id] = new NpcTrack(npc.Id);
    }

    private long MergeTicks => (_world.Context.SampleTicks * 3) / 2;

    public void OnEvent(IWorldEvent e)
    {
        switch (e)
        {
            case AnomalyCommitted c:
                var last = _acts.Count > 0 ? _acts[^1] : null;
                if (last is not null && last.ActionType == c.Anomaly.ActionType && last.NormId == c.Anomaly.NormId && c.Tick - last.LastTick <= MergeTicks)
                {
                    last.Samples++;
                    last.LastTick = c.Tick;
                    _actsByAnomaly[c.Anomaly.Id] = last;
                }
                else
                {
                    var row = new ActRow(c.Anomaly, c.Tick);
                    _acts.Add(row);
                    _actsByAnomaly[c.Anomaly.Id] = row;
                }

                break;
            case AnomalyNoticed n:
                _npcs[n.NpcId].Noticed(n, MergeTicks, Seconds(n.Tick));
                if (_actsByAnomaly.TryGetValue(n.Anomaly.Id, out var act)) act.Witness(n);
                break;
            case GossipSpread g:
                _npcs[g.NpcId].Gossip(g.FromNpcId, g.Amount);
                break;
            case AlarmRaised a:
                _npcs[a.NpcId].Alarmed(Seconds(a.Tick), a.WitnessId, a.Amount, a.SuspicionAfter);
                break;
            case NpcStateChanged s:
                var npc = _world.State.Everyone.First(x => x.Id == s.NpcId);
                _npcs[s.NpcId].StateChanged(Seconds(s.Tick), s.From, s.To, npc.Suspicion);
                break;
        }
    }

    /// <summary>Samples every NPC's suspicion after a tick (for peaks and the final decay).</summary>
    public void AfterTick()
    {
        foreach (var npc in _world.State.Everyone) _npcs[npc.Id].Sample(npc.Suspicion, _world.TimeSeconds);
    }

    public void Print(TextWriter output)
    {
        var b = _world.Config.Balance;
        var st = b.States;
        output.WriteLine();
        output.WriteLine(Inv($"== suspicion timeline — thresholds: uneasy {st.UneasyEnter}, suspicious {st.SuspiciousEnter}, hostile {st.HostileEnter}"));
        output.WriteLine(Inv($"   gain {b.Suspicion.Gain} × act weight × perception strength × alertness × repeat bonus (1 + min({b.Suspicion.RepeatBonusMax}, {b.Suspicion.RepeatBonusPerNotice} × wariness));"));
        output.WriteLine(Inv($"   decay {b.Suspicion.DecayPerSecond}/s after {b.Suspicion.DecayDelaySeconds}s without a new act; gossip {b.Suspicion.GossipRatePerSecond}/s within {b.Suspicion.GossipRadius} tiles, up to {b.Suspicion.GossipCeiling} × the source"));
        if (b.Suspicion.ShockSuspicion > 0)
            output.WriteLine(Inv($"   shock: an act of weight ≥ {b.Suspicion.ShockMinWeight} seen at strength ≥ {b.Suspicion.ShockMinStrength} lifts the witness to ≥ {b.Suspicion.ShockSuspicion}; it alerts NPCs within {b.Suspicion.AlertRadius} tiles (+{b.Suspicion.AlertShare} × its suspicion)"));
        var involved = _npcs.Values.Where(t => t.Involved).OrderByDescending(t => t.Peak).ToList();
        if (involved.Count == 0) output.WriteLine("   nobody perceived anything.");
        foreach (var track in involved) track.Print(output, _world, st.HostileEnter);

        output.WriteLine();
        output.WriteLine("== acts — time, norm, weight, loudness, samples, witnesses, total gain, strongest witness");
        foreach (var act in _acts) act.Print(output, Seconds(act.FirstTick));
        var seen = _acts.Count(a => a.Witnesses.Count > 0);
        output.WriteLine(Inv($"   {_acts.Count} act(s), {seen} witnessed by anyone; peak suspicion {(involved.Count > 0 ? involved[0].Peak : 0):0.00} ({(involved.Count > 0 ? involved[0].Id : "-")})"));
    }

    private double Seconds(long tick) => tick * _world.TickSeconds;

    private static string Inv(FormattableString s) => s.ToString(CultureInfo.InvariantCulture);

    private sealed class NpcTrack
    {
        private readonly List<string> _lines = new();
        private readonly Dictionary<string, float> _gossipFrom = new();
        private float _lastAfter = -1;
        private double _lastActSeconds;
        private float _gossipSince;
        private Pending? _pending;
        private float _final;

        public NpcTrack(string id) => Id = id;

        public string Id { get; }
        public float Peak { get; private set; }
        public double PeakSeconds { get; private set; }
        public bool Involved => _lines.Count > 0 || _pending is not null || _gossipFrom.Count > 0;
        private int Acts { get; set; }
        private float GainTotal { get; set; }
        private float AlarmTotal { get; set; }

        public void Noticed(AnomalyNoticed n, long mergeTicks, double seconds)
        {
            Acts++;
            GainTotal += n.Gain;
            var before = n.SuspicionAfter - n.Gain;
            if (_pending is { } p && p.ActionType == n.Anomaly.ActionType && n.Tick - p.LastTick <= mergeTicks)
            {
                p.Add(n, seconds);
                return;
            }

            Flush();
            if (_lastAfter >= 0)
            {
                var decay = MathF.Max(0, _lastAfter + _gossipSince - before);
                var quiet = seconds - _lastActSeconds;
                if (quiet >= 0.5 || decay >= 0.005f || _gossipSince >= 0.005f)
                    _lines.Add(Inv($"            … {quiet:0.0}s quiet: decay −{decay:0.00}{(_gossipSince >= 0.005f ? Inv($", gossip +{_gossipSince:0.00}") : "")}"));
            }

            _gossipSince = 0; // gossip from here on counts towards the gap after this act
            _pending = new Pending(n, seconds, before);
        }

        public void Gossip(string from, float amount)
        {
            _gossipSince += amount;
            _gossipFrom[from] = _gossipFrom.GetValueOrDefault(from) + amount;
        }

        /// <summary>A shocked witness alerted this NPC: its own line, and the baseline the next decay is measured from.</summary>
        public void Alarmed(double seconds, string witness, float amount, float after)
        {
            Flush();
            AlarmTotal += amount;
            _lines.Add(Inv($"   {seconds,7:0.00}s  alarmed by {witness} → +{amount:0.00}: {after - amount:0.00} → {after:0.00}"));
            _lastAfter = after;
            _lastActSeconds = seconds;
            _gossipSince = 0;
        }

        public void StateChanged(double seconds, NpcMood from, NpcMood to, float suspicion)
        {
            Flush();
            _lines.Add(Inv($"   {seconds,7:0.00}s  {from} → {to} (suspicion {suspicion:0.00})"));
        }

        public void Sample(float suspicion, double seconds)
        {
            _final = suspicion;
            if (suspicion <= Peak) return;
            Peak = suspicion;
            PeakSeconds = seconds;
        }

        public void Print(TextWriter output, World world, float hostileEnter)
        {
            Flush();
            var npc = world.State.Everyone.First(n => n.Id == Id);
            var alertness = world.Context.Lookup.Npcs[Id].Alertness;
            var gossip = _gossipFrom.Values.Sum();
            var topSource = _gossipFrom.Count > 0 ? _gossipFrom.MaxBy(kv => kv.Value).Key : null;
            var gap = hostileEnter - Peak;
            output.WriteLine();
            output.WriteLine(Inv($"-- {Id} (alertness {alertness}): {Acts} sighting(s), gain +{GainTotal:0.00}, alarm +{AlarmTotal:0.00}, gossip +{gossip:0.00}{(topSource is null ? "" : $" (mostly from {topSource})")}"));
            output.WriteLine(Inv($"   peak {Peak:0.00} at {PeakSeconds:0.0}s — {(gap > 0 ? Inv($"{gap:0.00} short of hostile") : "reached hostile")}; final {_final:0.00}, {npc.Mood}"));
            foreach (var line in _lines) output.WriteLine(line);
            if (_lastAfter >= 0 && _final < _lastAfter + _gossipSince - 0.0005f)
                output.WriteLine(Inv($"            … to the end: decay −{_lastAfter + _gossipSince - _final:0.00}"));
        }

        private void Flush()
        {
            if (_pending is not { } p) return;
            _lines.Add(p.Describe());
            _lastAfter = p.After;
            _lastActSeconds = p.LastSeconds;
            _pending = null;
        }

        private sealed class Pending
        {
            private readonly Anomaly _anomaly;
            private readonly double _seconds;
            private readonly bool _heard;
            private readonly float _strength;
            private bool _shocked;
            private readonly float _distance;
            private readonly float _before;
            private float _gain;
            private float _repeatMax;
            private int _samples = 1;

            public Pending(AnomalyNoticed n, double seconds, float before)
            {
                _anomaly = n.Anomaly;
                _seconds = seconds;
                _heard = n.Heard;
                _shocked = n.Shocked;
                _strength = n.Strength;
                _distance = n.Distance;
                _before = before;
                _gain = n.Gain;
                _repeatMax = n.Repeat;
                After = n.SuspicionAfter;
                LastTick = n.Tick;
                LastSeconds = seconds;
            }

            public string ActionType => _anomaly.ActionType;
            public long LastTick { get; private set; }
            public double LastSeconds { get; private set; }
            public float After { get; private set; }

            public void Add(AnomalyNoticed n, double seconds)
            {
                _samples++;
                _gain += n.Gain;
                _repeatMax = MathF.Max(_repeatMax, n.Repeat);
                _shocked |= n.Shocked;
                After = n.SuspicionAfter;
                LastSeconds = seconds;
                LastTick = n.Tick;
            }

            public string Describe() =>
                Inv($"   {_seconds,7:0.00}s  {(_heard ? "heard" : "saw  ")} {_anomaly.NormId,-11} \"{_anomaly.Reason}\" w={_anomaly.Score:0.00} d={_distance:0.0} str={_strength:0.00} ×{_repeatMax:0.00}") +
                Inv($"{(_samples > 1 ? Inv($" ({_samples} samples)") : "")}{(_shocked ? " SHOCK" : "")} → +{_gain:0.00}: {_before:0.00} → {After:0.00}");
        }
    }

    private sealed class ActRow
    {
        public ActRow(Anomaly anomaly, long tick)
        {
            Anomaly = anomaly;
            FirstTick = LastTick = tick;
        }

        public Anomaly Anomaly { get; }
        public string ActionType => Anomaly.ActionType;
        public string NormId => Anomaly.NormId;
        public long FirstTick { get; }
        public long LastTick { get; set; }
        public int Samples { get; set; } = 1;
        public Dictionary<string, (float Gain, float Distance, bool Heard)> Witnesses { get; } = new();

        public void Witness(AnomalyNoticed n)
        {
            var had = Witnesses.GetValueOrDefault(n.NpcId);
            Witnesses[n.NpcId] = (had.Gain + n.Gain, had.Distance == 0 ? n.Distance : MathF.Min(had.Distance, n.Distance), had.Heard || n.Heard);
        }

        public void Print(TextWriter output, double seconds)
        {
            var total = Witnesses.Values.Sum(w => w.Gain);
            var top = Witnesses.Count > 0 ? Witnesses.MaxBy(kv => kv.Value.Gain) : default;
            output.WriteLine(
                Inv($"   {seconds,7:0.00}s  {Anomaly.NormId,-11} w={Anomaly.Score:0.00} loud={Anomaly.Loudness:0.0}{(Samples > 1 ? Inv($" ×{Samples}") : "")}  \"{Anomaly.Reason}\"  ") +
                Inv($"{Witnesses.Count} witness(es), +{total:0.00}{(Witnesses.Count > 0 ? Inv($" (strongest {top.Key} +{top.Value.Gain:0.00} at {top.Value.Distance:0.0}{(top.Value.Heard ? ", heard" : "")})") : "")}"));
        }
    }
}
