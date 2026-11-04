using System.Globalization;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.SimRunner;

/// <summary>
/// Replays a command script headless and prints a timeline (tick, anomalies, tension, NPCs per state)
/// so balance changes can be judged from numbers instead of play sessions. Exits with 1 when a required script wait
/// timed out, so scripted scenarios cannot pass silently.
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
            output.WriteLine("Usage: Wdid.SimRunner [--seed N] --script path.json [--every seconds] [--data folder] [--quiet]");
            return 2;
        }

        var config = options.DataDirectory is null ? GameDataLoader.LoadDefault() : GameDataLoader.LoadFromDirectory(options.DataDirectory);
        var script = options.ScriptPath is null
            ? new CommandScript { Name = "idle", MaxSeconds = 30, Steps = new[] { new ScriptStep { Wait = "seconds", Seconds = 30 } } }
            : CommandScript.Load(options.ScriptPath);

        var bus = new EventBus();
        var world = World.CreateNew(config, options.Seed, bus);
        var runner = new ScriptRunner(world, script);
        var anomaliesSinceLine = 0;
        var noticedSinceLine = 0;
        var eventLines = new List<string>();
        double? firstHostile = null;
        bus.Subscribe(e =>
        {
            switch (e)
            {
                case DreamTurnedHostile: firstHostile ??= world.TimeSeconds; break;
                case AnomalyCommitted: anomaliesSinceLine++; break;
                case AnomalyNoticed: noticedSinceLine++; break;
            }

            var line = Describe(e, world);
            if (line is not null) eventLines.Add($"    {Time(world)} {line}");
        });

        output.WriteLine($"== {script.Name} (seed {options.Seed}) — {script.Description}");
        output.WriteLine("  time   tick  step             anom  seen  tension  Fr Un Su Ho Se Ca  hidden");
        var everyTicks = Math.Max(1, (int)Math.Round(options.EverySeconds / world.TickSeconds));
        while (!runner.Finished && !world.State.Mission.Completed)
        {
            runner.BeforeTick();
            world.Tick();
            if (!options.Quiet) foreach (var l in eventLines) output.WriteLine(l);
            eventLines.Clear();
            if (world.State.Tick % everyTicks == 0)
            {
                output.WriteLine(TimelineLine(world, anomaliesSinceLine, noticedSinceLine));
                anomaliesSinceLine = noticedSinceLine = 0;
            }
        }

        output.WriteLine(TimelineLine(world, anomaliesSinceLine, noticedSinceLine));
        foreach (var m in runner.Messages) output.WriteLine($"  script: {m}");
        SummaryPrinter.Print(world, firstHostile, output);
        if (!runner.Failed) return 0;

        // A scenario that no longer happens as written must not look like a pass (exit 1, like a failing test).
        output.WriteLine($"== SCRIPT FAILED: {runner.Timeouts} required wait(s) timed out (mark a step \"optional\": true if it may legitimately not happen)");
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

    private static string? Describe(IWorldEvent e, World w) => e switch
    {
        AnomalyCommitted a => $"anomaly: {a.Anomaly.Reason}",
        MissionStepCompleted m => $"mission step completed: {m.StepId}",
        MissionStepStarted m => $"mission step: {m.Text}",
        MissionCompleted => "MISSION COMPLETE",
        DreamTurnedHostile => "THE DREAM TURNS HOSTILE",
        DreamCalmed => "the dream calms down",
        DreamCollapsed => "DREAM COLLAPSED — respawn at checkpoint",
        PlayerHidden h => $"player hides ({h.SpotId})",
        PlayerLeftHiding h => $"player leaves hiding ({h.SpotId}{(h.Forced ? ", FOUND" : "")})",
        HideRefused r => $"cannot hide: {r.Reason}",
        PlayerAttacked a => $"attacked by {a.NpcId}",
        MiniGameSucceeded m => $"mini-game won ({m.GameId})",
        MiniGameFailed m => $"mini-game failed ({m.GameId})",
        TrainDeparted => "the train departed",
        TrainArrived => "a train arrived",
        _ => null,
    };
}
