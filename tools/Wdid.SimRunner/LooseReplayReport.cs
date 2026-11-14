using System.Globalization;
using Wdid.Core.Recording;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.SimRunner;

/// <summary>
/// The <c>--replay-loose</c> result: hostile episodes, collapses and peak suspicion of a recording replayed under other
/// data — counted up to the tick where the run diverges from the recorded one (the trustworthy part), and for the whole run.
/// The last line is one machine-readable summary for comparing balance experiments.
/// </summary>
internal sealed class LooseReplayReport
{
    private readonly World _world;
    private readonly ReplayDivergence? _divergence;
    private readonly Dictionary<string, float> _peakUntil = new();
    private readonly Dictionary<string, float> _peakWhole = new();
    private int _hostileUntil;
    private int _collapsesUntil;
    private double? _firstHostileUntil;
    private bool _frozen;

    public LooseReplayReport(World world, ReplayDivergence? divergence)
    {
        _world = world;
        _divergence = divergence;
    }

    /// <summary>Call after each tick of the loose world (after <see cref="ReplayDivergence.AfterTick"/>).</summary>
    public void AfterTick()
    {
        var s = _world.State;
        foreach (var npc in s.Npcs) _peakWhole[npc.Id] = MathF.Max(_peakWhole.GetValueOrDefault(npc.Id), npc.Suspicion);
        if (_frozen) return;
        if (_divergence?.Diverged == true)
        {
            _frozen = true; // the diverging tick itself no longer counts
            return;
        }

        foreach (var npc in s.Npcs) _peakUntil[npc.Id] = MathF.Max(_peakUntil.GetValueOrDefault(npc.Id), npc.Suspicion);
        _hostileUntil = s.Dream.HostileEpisodes;
        _collapsesUntil = s.Dream.Collapses;
        if (_firstHostileUntil is null && s.Npcs.Any(n => n.Mood == NpcMood.Hostile)) _firstHostileUntil = _world.TimeSeconds;
    }

    public void Print(TextWriter output, RunRecording recording)
    {
        var s = _world.State;
        var ticks = _world.TickSeconds;
        var states = _world.Config.Balance.States;
        string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        string Peak(Dictionary<string, float> peaks) =>
            peaks.Count == 0 ? "0.00" : string.Create(CultureInfo.InvariantCulture, $"{peaks.Values.Max():0.00} ({peaks.MaxBy(kv => kv.Value).Key})");
        var until = _divergence is null ? "unknown (no reference: the recording's data is not the built-in data)"
            : _divergence.DivergedAtTick is { } t ? $"{F(t * ticks)}s (tick {t}): {_divergence.Reason}"
            : $"never — the whole run ({F(recording.Summary.FinalTick * ticks)}s) still means what the player did";
        output.WriteLine();
        output.WriteLine($"== loose replay under data {_world.Config.DataVersion} (recorded with {recording.DataVersion})");
        output.WriteLine($"   diverges: {until}");
        if (_divergence?.ReferenceDifferences is { Count: > 0 } changed)
            output.WriteLine($"   NOTE: today's code no longer reproduces the recording exactly ({changed[0]}{(changed.Count > 1 ? $", +{changed.Count - 1} more" : "")}); " +
                             "divergence is measured against today's code with the recorded data");
        output.WriteLine($"   up to divergence: hostile episodes {_hostileUntil}{(_firstHostileUntil is { } h ? $" (first {F(h)}s)" : "")}, collapses {_collapsesUntil}, " +
                         $"peak suspicion {Peak(_peakUntil)}, NPCs ≥ suspicious {_peakUntil.Values.Count(v => v >= states.SuspiciousEnter)}, " +
                         $"≥ hostile {_peakUntil.Values.Count(v => v >= states.HostileEnter)}");
        output.WriteLine($"   whole run{(_divergence?.Diverged == true ? " (unreliable after divergence)" : "")}: hostile episodes {s.Dream.HostileEpisodes}, collapses {s.Dream.Collapses}, " +
                         $"peak suspicion {Peak(_peakWhole)}, mission {(s.Mission.Completed ? "complete" : $"stopped at '{_world.Context.CurrentStep.Id}'")}");
        var divergedAt = _divergence?.DivergedAtTick is { } d ? F(d * ticks) : _divergence is null ? "?" : "never";
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"LOOSE diverged={divergedAt} hostile_until={_hostileUntil} collapses_until={_collapsesUntil} peak_until={(_peakUntil.Count == 0 ? 0 : _peakUntil.Values.Max()):0.00} " +
            $"suspicious_until={_peakUntil.Values.Count(v => v >= states.SuspiciousEnter)} hostile_whole={s.Dream.HostileEpisodes} collapses_whole={s.Dream.Collapses} complete={(s.Mission.Completed ? "yes" : "no")}"));
    }
}
