using Godot;
using Wdid.Core.Events;
using Wdid.Core.Recording;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Headless smoke test: loads the level, plays res://Tests/smoke_script.json through the real scene (walk into the café,
/// run, enter the kitchen, get spotted, hide, auto-win a mini-game, wait for the town to calm, finish the mission),
/// checks that the expected events happened and the views reacted, and that the scene's own command recording replays to the
/// identical state in a fresh Core world; then prints SMOKE TEST PASSED (exit 0) or the failures (exit 1).
/// </summary>
public partial class SmokeTest : Node
{
    private const int TicksPerFrame = 40;
    private const int MaxFrames = 850;
    private readonly List<IWorldEvent> _events = new();
    private GameRoot _root = null!;
    private ScriptRunner? _runner;
    private int _frames;
    private bool _sawOverlay;
    private bool _calmedAfterHiding;
    private bool _sawWatched;
    private bool _sawPulse;
    private bool _done;

    public override void _Ready()
    {
        var scene = GD.Load<PackedScene>("res://Scenes/Main.tscn");
        _root = scene.Instantiate<GameRoot>();
        _root.ScriptedMode = true;
        _root.Seed = 7;
        AddChild(_root);
        _root.Bus.Subscribe(_events.Add);
        var json = Godot.FileAccess.GetFileAsString("res://Tests/smoke_script.json");
        _runner = new ScriptRunner(_root.World, CommandScript.Parse(json, "smoke_script.json"));
        GD.Print("Smoke test: running scripted scenario…");
    }

    public override void _Process(double delta)
    {
        if (_done || _runner is null) return;
        _frames++;
        var world = _root.World;
        for (var i = 0; i < TicksPerFrame && !_runner.Finished && !world.State.Mission.Completed; i++)
        {
            _runner.BeforeTick();
            _root.Step();
            _sawOverlay |= _root.Overlay.Showing;
            _sawWatched |= _root.Notice.Watchers > 0;
            _sawPulse |= _root.Notice.PulseTick >= 0 && _root.Notice.PulseWitnesses > 0;
            if (_events.OfType<MiniGameSucceeded>().Any() && world.State.Npcs.All(n => n.Mood == NpcMood.Friendly))
                _calmedAfterHiding = true;
        }

        if (!_runner.Finished && !world.State.Mission.Completed && _frames < MaxFrames) return;
        if (_frames < 3) return; // let the views draw at least once
        _done = true;
        Report();
    }

    private IReadOnlyList<string>? _replayMismatches;

    /// <summary>Replays what the scene recorded (through <c>GameRoot.Step</c>) in a fresh world and compares the end state.</summary>
    private IReadOnlyList<string> ReplayMismatches()
    {
        if (_replayMismatches is not null) return _replayMismatches;
        var world = _root.World;
        if (world.Recorder is null) return _replayMismatches = new[] { "the scene did not attach a recorder" };
        var recording = RunRecording.Parse(world.Recorder.ToRecording(world).ToJson());
        var replayed = ReplayRunner.CreateWorld(world.Config, recording);
        var replay = new ReplayRunner(replayed, recording);
        while (!replay.Finished) { replay.BeforeTick(); replayed.Tick(); }
        return _replayMismatches = replay.Verify();
    }

    private void Report()
    {
        var world = _root.World;
        var checks = new List<(string Name, bool Ok)>
        {
            ("script finished without required timeouts", !_runner!.Failed),
            ("ran through the café (pace anomaly in the café)", _events.OfType<AnomalyCommitted>().Any(a => a.Anomaly.NormId == "pace" && a.Anomaly.ZoneId == "cafe")),
            ("entered the staff-only kitchen (private anomaly)", _events.OfType<AnomalyCommitted>().Any(a => a.Anomaly.NormId == "private")),
            ("got spotted (an NPC noticed an anomaly)", _events.OfType<AnomalyNoticed>().Any()),
            ("a projection reacted (left Friendly)", _events.OfType<NpcStateChanged>().Any(e => e.To != NpcMood.Friendly)),
            ("hid", _events.OfType<PlayerHidden>().Any()),
            ("mini-game overlay was shown", _sawOverlay),
            ("won a calm-down mini-game", _events.OfType<MiniGameSucceeded>().Any()),
            ("all projections calmed back to Friendly", _calmedAfterHiding),
            ("completed the mission", _events.OfType<MissionCompleted>().Any()),
            ("end-of-level summary is showing", _root.SummaryView.Showing && _root.SummaryView.Summary is { Anomalies: > 0 }),
            ("the readout saw watchers and a noticed act", _sawWatched && _sawPulse),
            ("awareness overlay and screen-edge indicator drew", _root.Awareness.DrawCount > 0 && _root.Vignette.PeakStrength > 0),
            ("HUD shows the mission", _root.Hud.MissionText.Contains("The Briefcase")),
            ("the scene's recording replays to the identical state", ReplayMismatches().Count == 0),
        };

        foreach (var m in _runner.Messages) GD.Print($"  script: {m}");
        foreach (var d in ReplayMismatches()) GD.Print($"  replay: {d}");
        foreach (var (name, ok) in checks) GD.Print($"  [{(ok ? "x" : " ")}] {name}");
        GD.Print($"  simulated {world.TimeSeconds:0.0} s in {_frames} frames; {world.State.Log.Count} log records; {world.Recorder?.Commands.Count ?? 0} commands recorded");
        var failed = checks.Where(c => !c.Ok).Select(c => c.Name).ToList();
        if (failed.Count == 0)
        {
            GD.Print("SMOKE TEST PASSED");
            GetTree().Quit(0);
        }
        else
        {
            GD.PrintErr($"SMOKE TEST FAILED: {string.Join("; ", failed)}");
            GetTree().Quit(1);
        }
    }
}
