using System.Globalization;
using Wdid.Core.Recording;
using Wdid.Core.Simulation;

namespace Wdid.SimRunner;

/// <summary>
/// Prints the <c>--replay-loose</c> result: hostile episodes, collapses and peak suspicion of a recording replayed under
/// other data — up to the tick where the run diverges from the recorded one (the trustworthy part), and for the whole run.
/// The numbers come from <see cref="LooseReplayStats"/> (the playtest balance tests assert the same ones); the last line
/// is one machine-readable summary for comparing balance experiments.
/// </summary>
internal sealed class LooseReplayReport
{
    private readonly World _world;
    private readonly ReplayDivergence? _divergence;
    private readonly LooseReplayStats _stats;

    public LooseReplayReport(World world, ReplayDivergence? divergence)
    {
        _world = world;
        _divergence = divergence;
        _stats = new LooseReplayStats(world, divergence);
    }

    /// <summary>Call after each tick of the loose world (after <see cref="ReplayDivergence.AfterTick"/>).</summary>
    public void AfterTick() => _stats.AfterTick();

    public void Print(TextWriter output, RunRecording recording)
    {
        var s = _world.State;
        var ticks = _world.TickSeconds;
        var states = _world.Config.Balance.States;
        string F(double v) => v.ToString("0.0", CultureInfo.InvariantCulture);
        string Peak(IReadOnlyDictionary<string, float> peaks) =>
            peaks.Count == 0 ? "0.00" : string.Create(CultureInfo.InvariantCulture, $"{peaks.Values.Max():0.00} ({peaks.MaxBy(kv => kv.Value).Key})");
        var until = _divergence is null
            ? $"unknown (no reference: the recording's data is neither the built-in data nor in a '{RecordedData.FolderName}' folder next to it)"
            : _divergence.DivergedAtTick is { } t ? $"{F(t * ticks)}s (tick {t}): {_divergence.Reason}"
            : $"never — the whole run ({F(recording.Summary.FinalTick * ticks)}s) still means what the player did";
        output.WriteLine();
        output.WriteLine($"== loose replay under data {_world.Config.DataVersion} (recorded with {recording.DataVersion})");
        output.WriteLine($"   diverges: {until}");
        if (_divergence?.ReferenceDifferences is { Count: > 0 } changed)
            output.WriteLine($"   NOTE: today's code no longer reproduces the recording exactly ({changed[0]}{(changed.Count > 1 ? $", +{changed.Count - 1} more" : "")}); " +
                             "divergence is measured against today's code with the recorded data");
        var suspicious = _stats.NpcsReaching(states.SuspiciousEnter);
        output.WriteLine($"   up to divergence: hostile episodes {_stats.HostileUntilDivergence}{(_stats.FirstHostileSeconds is { } h ? $" (first {F(h)}s)" : "")}, " +
                         $"collapses {_stats.CollapsesUntilDivergence}, peak suspicion {Peak(_stats.PeakUntilDivergence)}, " +
                         $"NPCs ≥ suspicious {suspicious}, ≥ hostile {_stats.NpcsReaching(states.HostileEnter)}");
        output.WriteLine($"   whole run{(_divergence?.Diverged == true ? " (unreliable after divergence)" : "")}: hostile episodes {s.Dream.HostileEpisodes}, collapses {s.Dream.Collapses}, " +
                         $"peak suspicion {Peak(_stats.PeakWholeRun)}, mission {(s.Mission.Completed ? "complete" : $"stopped at '{_world.Context.CurrentStep.Id}'")}");
        var divergedAt = _divergence?.DivergedAtTick is { } d ? F(d * ticks) : _divergence is null ? "?" : "never";
        output.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"LOOSE diverged={divergedAt} hostile_until={_stats.HostileUntilDivergence} collapses_until={_stats.CollapsesUntilDivergence} peak_until={_stats.HighestPeakUntilDivergence:0.00} " +
            $"suspicious_until={suspicious} hostile_whole={s.Dream.HostileEpisodes} collapses_whole={s.Dream.Collapses} complete={(s.Mission.Completed ? "yes" : "no")}"));
    }
}
