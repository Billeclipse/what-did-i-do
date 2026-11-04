using System.Globalization;
using Godot;
using Wdid.Core.Scripting;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Long headless run: replays the chaotic script through the real Main scene at max speed, restarting the scene for each
/// run (new seed), until <c>--minutes</c> (default 6) of game time have been simulated. Every few hundred ticks the
/// simulation is paused for a while and the managed bytes allocated per rendered frame are measured (the views must not
/// allocate). At the end the scene is freed and the node count must return to the baseline. Prints SOAK TEST PASSED
/// (exit 0) or the failures (exit 1) — including any run whose script had a required wait time out; godot-check.sh
/// additionally fails on any leak/ERROR/FATAL line at shutdown.
/// Args (after --): --minutes N, --script path/to/script.json.
/// </summary>
public partial class SoakTest : Node
{
    private const int TicksPerFrame = 60;
    private const int MeasureEveryTicks = 400;
    private const int PauseFrames = 30;
    private const int WarmFrames = 3;
    private const long MaxBytesPerFrame = 256;

    private readonly List<string> _failures = new();
    private string _scriptJson = "";
    private double _targetSeconds = 360;
    private double _simulated;
    private int _runs;
    private ulong _seed = 1;
    private GameRoot? _root;
    private ScriptRunner? _runner;
    private long _ticksSinceMeasure;
    private int _pauseFrame = -1;
    private long _allocMark;
    private long _worstBytesPerFrame;
    private int _measuredFrames;
    private long _draws;
    private int _baselineNodes;
    private int _teardownFrames = -1;

    public override void _Ready()
    {
        var args = OS.GetCmdlineUserArgs();
        var scriptPath = ProjectSettings.GlobalizePath("res://") + "../scripts/chaotic.json";
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--minutes") _targetSeconds = double.Parse(args[i + 1], CultureInfo.InvariantCulture) * 60;
            if (args[i] == "--script") scriptPath = args[i + 1];
        }

        _scriptJson = System.IO.File.ReadAllText(scriptPath);
        _baselineNodes = (int)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount);
        GD.Print($"Soak test: {_targetSeconds / 60:0.#} min of '{System.IO.Path.GetFileName(scriptPath)}' at {TicksPerFrame} ticks/frame");
        StartRun();
    }

    public override void _Process(double delta)
    {
        if (_teardownFrames >= 0)
        {
            if (++_teardownFrames >= 3) Finish();
            return;
        }

        if (_pauseFrame >= 0)
        {
            Measure();
            return;
        }

        var world = _root!.World;
        for (var i = 0; i < TicksPerFrame; i++)
        {
            if (_runner!.Finished || world.State.Mission.Completed)
            {
                EndRun();
                return;
            }

            _runner.BeforeTick();
            _root.Step();
            _simulated += world.TickSeconds;
            if (++_ticksSinceMeasure >= MeasureEveryTicks)
            {
                _ticksSinceMeasure = 0;
                _pauseFrame = 0;
                return;
            }
        }
    }

    /// <summary>Frames with no simulation ticks: whatever is allocated now is allocated by drawing/UI code.</summary>
    private void Measure()
    {
        var now = GC.GetAllocatedBytesForCurrentThread();
        if (_pauseFrame > WarmFrames)
        {
            _worstBytesPerFrame = Math.Max(_worstBytesPerFrame, now - _allocMark);
            _measuredFrames++;
        }

        _allocMark = now;
        if (++_pauseFrame > PauseFrames) _pauseFrame = -1;
    }

    private void StartRun()
    {
        _root = GD.Load<PackedScene>("res://Scenes/Main.tscn").Instantiate<GameRoot>();
        _root.ScriptedMode = true;
        _root.Seed = _seed++;
        AddChild(_root);
        _runner = new ScriptRunner(_root.World, CommandScript.Parse(_scriptJson, "soak"));
        _runs++;
    }

    private void EndRun()
    {
        _draws += _root!.Actors.DrawCount;
        if (_runner!.Failed)
        {
            // Same rule as SimRunner and the tests: a required script wait that timed out is a failure, not a footnote.
            _failures.Add($"run {_runs} (seed {_root.Seed}) had {_runner.Timeouts} required script timeout(s), ended at step '{_root.World.Context.CurrentStep.Id}'");
            foreach (var m in _runner.Messages) GD.Print($"  script: {m}");
        }
        RemoveChild(_root);
        _root.QueueFree();
        _root = null;
        if (_simulated >= _targetSeconds) _teardownFrames = 0;
        else StartRun();
    }

    private void Finish()
    {
        var nodes = (int)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount);
        var orphans = (int)Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount);
        GD.Print($"  simulated {_simulated / 60:0.0} min in {_runs} runs; views drew {_draws} frames");
        GD.Print($"  measured {_measuredFrames} paused frames: worst {_worstBytesPerFrame} managed bytes/frame (limit {MaxBytesPerFrame})");
        GD.Print($"  nodes after teardown: {nodes} (baseline {_baselineNodes}), orphan nodes: {orphans}");
        if (_draws == 0) _failures.Add("the views never drew");
        if (_measuredFrames == 0) _failures.Add("no frames were measured");
        if (_worstBytesPerFrame > MaxBytesPerFrame) _failures.Add($"views allocate {_worstBytesPerFrame} bytes per frame");
        if (nodes != _baselineNodes) _failures.Add($"{nodes - _baselineNodes} nodes left behind after freeing the scene");
        if (orphans != 0) _failures.Add($"{orphans} orphan nodes");
        if (_failures.Count == 0)
        {
            GD.Print("SOAK TEST PASSED");
            GetTree().Quit(0);
        }
        else
        {
            GD.PrintErr("SOAK TEST FAILED: " + string.Join("; ", _failures));
            GetTree().Quit(1);
        }
    }
}
