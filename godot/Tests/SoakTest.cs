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
/// Several <c>--script</c> arguments take turns, one per run; when any of them wears a role, at least one measured frame must
/// have shown the role views (a worn uniform and badge, a change, a request or a "knows" eye).
/// Args (after --): --minutes N, --script path/to/script.json (repeatable).
/// </summary>
public partial class SoakTest : Node
{
    private const int TicksPerFrame = 60;
    private const int MeasureEveryTicks = 400;
    private const int PauseFrames = 30;
    private const int WarmFrames = 3;
    private const long MaxBytesPerFrame = 256;

    private readonly List<string> _failures = new();
    private readonly List<(string Name, string Json)> _scripts = new();
    private double _targetSeconds = 360;
    private double _simulated;
    private int _runs;
    private ulong _seed = 1;
    private GameRoot? _root;
    private SoundBoard? _sound;
    private readonly int[] _own = new int[Enum.GetValues<SoundId>().Length]; // started by this test, not by the game
    private ScriptRunner? _runner;
    private long _ticksSinceMeasure;
    private int _pauseFrame = -1;
    private long _allocMark;
    private long _worstBytesPerFrame;
    private int _measuredFrames;
    private long _draws;
    private int _baselineNodes;
    private int _teardownFrames = -1;
    private long _roleFramesMark;
    private int _measuredRoleFrames;
    private long _roleDraws;

    public override void _Ready()
    {
        _sound = App.Of(this).Sound;
        _sound.Finish();
        GetWindow().Size = new Vector2I(1280, 720); // what is on the screen decides what is heard
        var args = OS.GetCmdlineUserArgs();
        var paths = new List<string>();
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--minutes") _targetSeconds = double.Parse(args[i + 1], CultureInfo.InvariantCulture) * 60;
            if (args[i] == "--script") paths.Add(args[i + 1]);
        }

        if (paths.Count == 0) paths.Add(ProjectSettings.GlobalizePath("res://") + "../scripts/chaotic.json");
        foreach (var path in paths) _scripts.Add((System.IO.Path.GetFileName(path), System.IO.File.ReadAllText(path)));
        _baselineNodes = (int)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount);
        GD.Print($"Soak test: {_targetSeconds / 60:0.#} min of {string.Join(", ", _scripts.Select(s => $"'{s.Name}'"))} at {TicksPerFrame} ticks/frame");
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

        _sound!.StopEffects(); // three simulated seconds a frame: the last frame's sounds are long over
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
        var id = _pauseFrame % _own.Length;
        _own[id] -= _sound!.Played[id];
        _sound.Play((SoundId)id); // playing must not allocate either
        _own[id] += _sound.Played[id];
        var now = GC.GetAllocatedBytesForCurrentThread();
        var roleFrames = _root!.RoleView.RoleFrames;
        if (_pauseFrame > WarmFrames)
        {
            _worstBytesPerFrame = Math.Max(_worstBytesPerFrame, now - _allocMark);
            _measuredFrames++;
            if (roleFrames > _roleFramesMark) _measuredRoleFrames++;
        }

        _roleFramesMark = roleFrames;
        _allocMark = now;
        if (++_pauseFrame > PauseFrames) _pauseFrame = -1;
    }

    private void StartRun()
    {
        _root = GD.Load<PackedScene>("res://Scenes/Main.tscn").Instantiate<GameRoot>();
        _root.ScriptedMode = true;
        _root.Seed = _seed++;
        AddChild(_root);
        var (name, json) = _scripts[_runs % _scripts.Count];
        _runner = new ScriptRunner(_root.World, CommandScript.Parse(json, name));
        _runs++;
    }

    private void EndRun()
    {
        _draws += _root!.Actors.DrawCount;
        _roleDraws += _root.RoleView.RoleFrames;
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
        SetProcess(false);
        var nodes = (int)Performance.GetMonitor(Performance.Monitor.ObjectNodeCount);
        var orphans = (int)Performance.GetMonitor(Performance.Monitor.ObjectOrphanNodeCount);
        GD.Print($"  simulated {_simulated / 60:0.0} min in {_runs} runs; views drew {_draws} frames");
        GD.Print($"  measured {_measuredFrames} paused frames: worst {_worstBytesPerFrame} managed bytes/frame (limit {MaxBytesPerFrame})");
        GD.Print($"  role views on screen in {_roleDraws} drawn frames, {_measuredRoleFrames} of them measured");
        GD.Print($"  nodes after teardown: {nodes} (baseline {_baselineNodes}), orphan nodes: {orphans}");
        var plays = _sound!.Played.Sum();
        GD.Print($"  started {plays} sounds");
        foreach (var id in new[] { SoundId.TurnsHostile, SoundId.Hit, SoundId.Alarm, SoundId.ChangeClothes, SoundId.Bend, SoundId.Collapse })
            if (_sound.Played[(int)id] == _own[(int)id]) _failures.Add($"{id} was never heard");
        if (_draws == 0) _failures.Add("the views never drew");
        if (_measuredFrames == 0) _failures.Add("no frames were measured");
        if (_scripts.Any(s => s.Json.Contains("changeRole")) && _measuredRoleFrames == 0)
            _failures.Add("a role script ran but no measured frame showed the role views");
        if (_worstBytesPerFrame > MaxBytesPerFrame) _failures.Add($"views allocate {_worstBytesPerFrame} bytes per frame");
        if (nodes != _baselineNodes) _failures.Add($"{nodes - _baselineNodes} nodes left behind after freeing the scene");
        if (orphans != 0) _failures.Add($"{orphans} orphan nodes");
        if (_failures.Count == 0)
        {
            GD.Print("SOAK TEST PASSED");
            App.Of(this).Quit(0);
        }
        else
        {
            GD.PrintErr("SOAK TEST FAILED: " + string.Join("; ", _failures));
            App.Of(this).Quit(1);
        }
    }
}
