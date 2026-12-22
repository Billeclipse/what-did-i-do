using System.Globalization;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Recording;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.SimRunner;

/// <summary>
/// Plays a command script — or replays a recording of real play (<c>--replay</c>) — headless and prints a timeline (tick,
/// anomalies, tension, NPCs per state) so balance changes can be judged from numbers instead of play sessions;
/// <c>--timeline</c> adds the per-NPC suspicion account; <c>--replay-loose</c> replays a recording under the current (or
/// <c>--data</c>) data without the end-state check, to try balance changes on real play; <c>--layer N</c> starts a script
/// in a deeper layer of the dream. A script that descends is played through every layer it reaches. Exits with 1 when a required script
/// wait timed out or an exact replay did not reproduce its recording, and with 2 on bad arguments or (exact replay) a
/// recording made with other data.
/// </summary>
internal static class SimRunnerApp
{
    public static int Run(string[] args, TextWriter output)
    {
        SimRunnerOptions options;
        try
        {
            options = SimRunnerOptions.Parse(args);
        }
        catch (ArgumentException e)
        {
            output.WriteLine(e.Message);
            output.WriteLine(SimRunnerOptions.Usage);
            return 2;
        }

        var config = options.DataDirectory is null ? GameDataLoader.LoadDefault() : GameDataLoader.LoadFromDirectory(options.DataDirectory);
        var bus = new EventBus();
        World world;
        ScriptRunner? runner = null;
        ReplayRunner? replay = null;
        RunRecording? recording = null;
        ReplayDivergence? divergence = null;
        if (options.ReplayPath is { } replayPath)
        {
            recording = RunRecording.Load(replayPath);
            var recordedData = RecordedData.Find(replayPath, recording, GameDataLoader.LoadDefault());

            // An exact replay needs the recorded data: without --data, fall back to the snapshot kept next to the recording.
            if (!options.Loose && options.DataDirectory is null && recordedData is not null) config = recordedData;
            try
            {
                world = options.Loose ? ReplayRunner.CreateLooseWorld(config, recording, bus) : ReplayRunner.CreateWorld(config, recording, bus);
            }
            catch (InvalidDataException e)
            {
                output.WriteLine(e.Message);
                return 2;
            }

            if (options.Loose && recordedData is not null) divergence = new ReplayDivergence(recordedData, recording);

            replay = new ReplayRunner(world, recording);
            output.WriteLine($"== replay of {Path.GetFileName(replayPath)} (seed {recording.Seed}, data {recording.DataVersion}, recorded {recording.RecordedAt}, " +
                             $"{recording.Commands.Count} commands, {recording.Summary.FinalTick} ticks)");
        }
        else
        {
            var script = options.ScriptPath is null
                ? new CommandScript { Name = "idle", MaxSeconds = 30, Steps = new[] { new ScriptStep { Wait = "seconds", Seconds = 30 } } }
                : CommandScript.Load(options.ScriptPath);
            if (options.Layer > Wdid.Core.Layers.LayerComposer.Count(config))
            {
                output.WriteLine($"--layer {options.Layer}: the dream has only {Wdid.Core.Layers.LayerComposer.Count(config)} layer(s).");
                return 2;
            }

            if (options.Carry is not null && config.Layers?.VerdictCarry.ContainsKey(options.Carry) != true)
            {
                output.WriteLine($"--carry {options.Carry}: no such verdict tier in verdictCarry (known: {string.Join(", ", config.Layers?.VerdictCarry.Keys ?? Enumerable.Empty<string>())}).");
                return 2;
            }

            world = World.CreateNew(config, options.Seed, bus, startLayer: options.Layer, startCarry: options.Carry);
            runner = new ScriptRunner(world, script);
            output.WriteLine($"== {script.Name} (seed {options.Seed}{(options.Layer > 1 ? $", starting in layer {options.Layer}{(options.Carry is null ? "" : $" after the verdict '{options.Carry}'")}" : "")}) — {script.Description}");
        }

        var timeline = options.Timeline ? new SuspicionTimeline(world) : null;
        var loose = options.Loose ? new LooseReplayReport(world, divergence) : null;
        world.Diagnostics = options.Timeline;
        var anomaliesSinceLine = 0;
        var noticedSinceLine = 0;
        var eventLines = new List<string>();
        double? firstHostile = null;
        bus.Subscribe(e =>
        {
            timeline?.OnEvent(e);
            switch (e)
            {
                case DreamTurnedHostile: firstHostile ??= world.TimeSeconds; break;
                case LayerChanged: timeline?.OnLayerChanged(); break;
                case AnomalyCommitted: anomaliesSinceLine++; break;
                case AnomalyNoticed: noticedSinceLine++; break;
            }

            var line = Describe(e, world);
            if (line is not null) eventLines.Add($"    {Time(world)} {line}");
        });

        output.WriteLine("  time   tick  step             anom  seen  tension  Fr Un Su Ho Se Ca  hidden");
        var everyTicks = Math.Max(1, (int)Math.Round(options.EverySeconds / world.TickSeconds));
        bool Finished() => runner?.Done ?? replay!.Done;
        while (!Finished())
        {
            runner?.BeforeTick();
            replay?.BeforeTick();
            world.Tick();
            divergence?.AfterTick(world);
            loose?.AfterTick();
            timeline?.AfterTick();
            if (!options.Quiet) foreach (var l in eventLines) output.WriteLine(l);
            eventLines.Clear();
            if (world.State.Tick % everyTicks == 0)
            {
                output.WriteLine(TimelineLine(world, anomaliesSinceLine, noticedSinceLine));
                anomaliesSinceLine = noticedSinceLine = 0;
            }
        }

        output.WriteLine(TimelineLine(world, anomaliesSinceLine, noticedSinceLine));
        if (runner is not null) foreach (var m in runner.Messages) output.WriteLine($"  script: {m}");
        SummaryPrinter.Print(world, firstHostile, output);
        timeline?.Print(output);
        if (loose is not null)
        {
            loose.Print(output, recording!);
            return 0;
        }

        if (replay is not null) return ReportReplay(replay, recording!, world, output);
        if (runner!.KickedOut) output.WriteLine("== THROWN OUT: the dream collapsed too often in this layer; the script stops where the mission starts again");
        if (!runner.Failed) return 0;

        // A scenario that no longer happens as written must not look like a pass (exit 1, like a failing test).
        output.WriteLine($"== SCRIPT FAILED: {runner.Timeouts} required wait(s) timed out (mark a step \"optional\": true if it may legitimately not happen)");
        return 1;
    }

    private static int ReportReplay(ReplayRunner replay, RunRecording recording, World world, TextWriter output)
    {
        var differences = replay.Verify();
        if (differences.Count == 0)
        {
            output.WriteLine($"== replay matches the recording (tick {world.State.Tick}, state {RunSummary.Of(world).StateHash})");
            return 0;
        }

        output.WriteLine("== REPLAY MISMATCH — the run was not reproduced:");
        foreach (var d in differences) output.WriteLine($"   {d}");
        if (ReplayRunner.BuildDifference(recording, BuildInfo.Id) is { } build) output.WriteLine($"   {build}");
        return 1;
    }

    private static string Time(World w) => string.Create(CultureInfo.InvariantCulture, $"{w.TimeSeconds,6:0.0}s");

    private static string TimelineLine(World w, int anomalies, int noticed)
    {
        var s = w.State;
        int Count(NpcMood m) => s.Npcs.Count(n => n.Mood == m);
        var step = s.Mission.Completed ? "(complete)" : w.Context.CurrentStep.Id;
        return string.Create(CultureInfo.InvariantCulture,
            $"{Time(w)} {s.Tick,6}  {step,-15} {anomalies,5} {noticed,5}  {s.Dream.Tension,7:0.0}  " +
            $"{Count(NpcMood.Friendly),2} {Count(NpcMood.Uneasy),2} {Count(NpcMood.Suspicious),2} {Count(NpcMood.Hostile),2} " +
            $"{Count(NpcMood.Searching),2} {Count(NpcMood.Calming),2}  {(s.Player.Hidden ? "yes" : "no")}");
    }

    private static string Seen(RoleChanged r) => r.Witnesses.Count == 0 ? " (unseen)" : $" — SEEN by {string.Join(", ", r.Witnesses)}";

    private static string? Describe(IWorldEvent e, World w) => e switch
    {
        AnomalyCommitted a => $"anomaly: {a.Anomaly.Reason}",
        MissionStepCompleted m => $"mission step completed: {m.StepId}",
        MissionStepStarted m => $"mission step: {m.Text}",
        MissionCompleted => "MISSION COMPLETE",
        DreamWon => "THE DREAM IS WON",
        LayerChanged { KickedOut: true, FromLayer: 1 } => "LAYER 1 STARTS OVER (second collapse)",
        LayerChanged { KickedOut: true } l => $"THROWN OUT of layer {l.FromLayer} — the mission starts again in layer {l.ToLayer} ({w.State.Everyone.Count()} projections)",
        LayerChanged l => $"DESCENT: layer {l.FromLayer} → layer {l.ToLayer} ({w.Context.Layer?.Name}, {w.State.Everyone.Count()} projections)",
        DreamTurnedHostile => "THE DREAM TURNS HOSTILE",
        DreamCalmed => "the dream calms down",
        DreamCollapsed => "DREAM COLLAPSED — respawn at checkpoint",
        DreamHint h => $"hint ({h.Cause} {h.Step}): {h.Turned} / {h.Text}",
        BendResisted b => $"the {b.PropId} resists the bend",
        UniformRefused u => $"cannot change: {u.Reason}",
        PlayerHidden h => $"player hides ({h.SpotId})",
        PlayerLeftHiding h => $"player leaves hiding ({h.SpotId}{(h.Forced ? ", FOUND" : "")})",
        HideRefused r => $"cannot hide: {r.Reason}",
        PlayerAttacked a => $"attacked by {a.NpcId}",
        AnomalyNoticed { Shocked: true } n => $"{n.NpcId} is shocked ({n.Anomaly.Reason})",
        MiniGameSucceeded m => $"mini-game won ({m.GameId})",
        MiniGameFailed m => $"mini-game failed ({m.GameId})",
        TrainDeparted => "the train departed",
        TrainArrived => "a train arrived",
        RoleChanged { RoleId: { } role } r => $"now a {role}{Seen(r)}",
        RoleChanged r => $"took off the {r.PreviousRoleId} uniform{Seen(r)}",
        DutyRequested d => $"{d.NpcId} asks for service ({d.Seconds:0.#}s)",
        DutyClosed { Served: true } d => $"served {d.NpcId}",
        DutyClosed d => $"IGNORED {d.NpcId}",
        _ => null,
    };
}
