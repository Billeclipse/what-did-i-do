using Godot;
using Wdid.Core.Commands;
using Wdid.Core.Events;
using Wdid.Core.Recording;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Summary;
using Wdid.Core.Systems;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Headless smoke test: loads the level, plays res://Tests/smoke_script.json through the real scene (walk into the café,
/// run, enter the kitchen, get spotted, hide, auto-win a mini-game, wait for the town to calm, finish the mission),
/// checks that the expected events happened and the views reacted, then descends one layer through the scene and lets it
/// run and draw there, checks that the scene's own command recording — descent included — replays to the
/// identical state in a fresh Core world, and finally forces a chase and a collapse for their views; then prints SMOKE TEST PASSED (exit 0) or the failures (exit 1).
/// </summary>
public partial class SmokeTest : Node
{
    private const int TicksPerFrame = 40;
    private const int MaxFrames = 850;
    private const int FramesInLayerTwo = 4;
    private readonly List<IWorldEvent> _events = new();
    private GameRoot _root = null!;
    private ScriptRunner? _runner;
    private int _frames;
    private bool _sawOverlay;
    private bool _calmedAfterHiding;
    private bool _sawWatched;
    private bool _sawBreathSpent;
    private bool _sawHostileLine;
    private bool _sawBlackout;
    private bool _sawHint;
    private bool _sawMarkedSpot;
    private bool _statusOnSpot;
    private bool _sawGoalMarker;
    private bool _pointedOutWhileCalm;
    private bool _sawPulse;
    private bool _done;
    private int _descendedFrames = -1;
    private bool _summaryAtMissionEnd;
    private string _summaryText = "";
    private string _layerHudBefore = "";
    private long _drawsAtDescent;
    private int _projectionsOnSurface;

    public override void _Ready()
    {
        App.Of(this).Sound.Finish();
        GetWindow().Size = new Vector2I(1280, 720); // headless windows are tiny, and what is on the screen matters for the sound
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
        App.Of(this).Sound.StopEffects(); // two simulated seconds a frame: the last frame's sounds are long over
        var world = _root.World;
        _sawGoalMarker |= _root.Hud.Marker.ShowsGoal;
        _statusOnSpot |= _root.Hud.StatusCoversASpot;
        _pointedOutWhileCalm |= !world.State.Dream.IsHostile && _root.Awareness.SpotsMarked == 1;
        for (var i = 0; _descendedFrames < 0 && i < TicksPerFrame && !_runner.Finished && !world.State.Mission.Completed; i++)
        {
            _runner.BeforeTick();
            _root.Step();
            _sawOverlay |= _root.Overlay.Showing;
            _sawWatched |= _root.Notice.Watchers > 0;
            _sawBreathSpent |= world.State.Player.SprintSpent > 0 && _root.Hud.BreathShown < 100;
            _sawPulse |= _root.Notice.PulseTick >= 0 && _root.Notice.PulseWitnesses > 0;
            if (_events.OfType<MiniGameSucceeded>().Any() && world.State.Npcs.All(n => n.Mood == NpcMood.Friendly))
                _calmedAfterHiding = true;
        }

        if (_descendedFrames >= 0)
        {
            // Second part: a few frames one layer down, so the views draw the new town (more Projections) at least once.
            if (_descendedFrames == 0) world.Enqueue(new HideCommand()); // nowhere near a hiding place
            for (var i = 0; i < 10; i++) _root.Step();
            if (++_descendedFrames < FramesInLayerTwo) return;
            _sawHostileLine |= _root.Hud.StatusText.Contains("lets nothing finish");
            _sawBlackout |= _root.Distortion.Dark >= 1f;
            _sawHint |= _root.Distortion.Dark >= 1f && _root.Distortion.BlackoutLine.Text == _events.OfType<DreamHint>().LastOrDefault()?.Text
                && _root.Distortion.LossLine.Visible && _root.Distortion.LossLine.Text == _events.OfType<DreamHint>().Last().Turned;
            _sawMarkedSpot |= _root.Awareness.SpotsMarked > 0;
            if (_descendedFrames < FramesInLayerTwo + 3)
            {
                // Third part: push the state into a chase, then a collapse (after the replay check, which this would spoil).
                ReplayMismatches();
                if (_descendedFrames == FramesInLayerTwo) world.State.Player.Position = new Wdid.Core.Geometry.GridPos(22, 15).Center; // near the phone booth
                world.State.Npcs[0].Suspicion = 1f;
                world.State.Npcs[0].Mood = NpcMood.Searching;
                world.State.Dream.IsHostile = true;
                if (_descendedFrames == FramesInLayerTwo + 1) world.State.Dream.AttackPressure = 100;
                for (var i = 0; i < 5; i++) _root.Step();
                return;
            }

            _root.Hud.ShowToast("news", keptSeconds: 3);
            for (var i = 0; i < 5; i++) _root.Hud.ShowToast($"chatter {i}");
            _done = true;
            Report();
            return;
        }

        if (!_runner.Finished && !world.State.Mission.Completed && _frames < MaxFrames) return;
        if (_frames < 3) return; // let the views draw at least once
        _summaryAtMissionEnd = _root.SummaryView.Showing && _root.SummaryView.Summary is { Anomalies: > 0 };
        _summaryText = _root.SummaryView.Showing ? _root.SummaryView.Text : "";
        _layerHudBefore = _root.Hud.LayerText;
        _drawsAtDescent = _root.Actors.DrawCount;
        _projectionsOnSurface = world.State.Everyone.Count();
        _root.Descend();
        _descendedFrames = 0;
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

    /// <summary>
    /// Fourth part: a whole careful descent in a scene of its own, for what only a won dream shows — the train rolling in
    /// under everybody's eyes, the ending and its skip, the final screen — and the records file in every broken state.
    /// </summary>
    private List<(string Name, bool Ok)> TheWayOut()
    {
        var root = GD.Load<PackedScene>("res://Scenes/Main.tscn").Instantiate<GameRoot>();
        root.ScriptedMode = true;
        root.Seed = 7;
        AddChild(root);
        root.Records = DreamRecords.Empty.WithLayer(root.World.LoadedConfig.Verdicts, 2, 999, "disturbing").Records; // only layer 2 was ever finished
        var cues = new List<UiCue>();
        root.Cue += cues.Add;
        var script = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../scripts/careful-layers.json";
        var runner = new ScriptRunner(root.World, CommandScript.Load(script));
        var (layerScreen, secondScreen) = ("", "");
        var (rolled, opened, stood, jumped) = (false, false, false, false);
        var last = 0f;
        while (!runner.Finished && !root.World.DreamWon)
        {
            App.Of(this).Sound.StopEffects();
            runner.BeforeTick();
            root.Step();
            root.Train.Update(root.World, 1f);
            var phase = TrainTraffic.Of(root.World.Config.Mission.Train, root.World.State.Mission).Phase;
            rolled |= phase == TrainPhase.Arriving && root.Train.Offset > 200f && root.Train.Light > 0f && root.World.State.Riding is { Count: 3 };
            opened |= phase == TrainPhase.Arriving && root.Train.Doors is > 0f and < 1f;
            stood |= phase == TrainPhase.Standing && root.Train.Offset == 0f && root.Train.Light == 0f;
            jumped |= root.Train.Visible && phase == TrainPhase.Standing && last > 4f;
            last = root.Train.Offset;
            if (root.SummaryView.Showing && root.World.State.Layer.Number == 1) layerScreen = root.SummaryView.Text + root.SummaryView.Cards + root.SummaryView.Stamp;
            if (root.SummaryView.Showing && root.World.State.Layer.Number == 2) secondScreen = root.SummaryView.Text;
        }

        var key = new InputEventKey { Pressed = true, PhysicalKeycode = Key.R };
        var started = root.Ending.Playing && !root.SummaryView.Showing && !root.Hud.Visible;
        root.Ending.Advance(1.5f);
        root.Ending._Input(key);
        var tooEarly = root.Ending.Playing;
        var left = root.Train.Offset > 100f;
        root.Ending.Advance(5f);
        var woke = root.Ending.Words == "YOU WOKE UP" && root.Ending.Visible;
        root.Ending._Input(key);
        var skipped = !root.Ending.Playing && root.SummaryView.Showing;
        root.SummaryView.Advance(10f);
        var text = root.SummaryView.Text;
        root.SummaryView.ToggleNumbers();
        var checks = new List<(string Name, bool Ok)>
        {
            ("the train rolled in with its passengers and its light, opened its doors and stood", rolled && opened && stood && !jumped),
            ("the screen after a layer: a stamp and one card", layerScreen.EndsWith("1UNNOTICED") && layerScreen.Contains("layer 1 of 3")),
            ("a first result says so; only a beaten one is a new best", layerScreen.Contains("First time") && !layerScreen.Contains("New best") && secondScreen.Contains("New best") && !secondScreen.Contains("First time")),
            ("winning the dream starts the ending, not the final screen", started && left),
            ("a key skips the ending only after two seconds", tooEarly && woke && skipped),
            ("the final screen: stamp, title, three cards, the next goal", root.SummaryView.Stamp == "UNNOTICED" && root.SummaryView.Cards == 3 && text.Contains("Draught") && text.Contains("The dream has never") && text.IndexOf("Draught", StringComparison.Ordinal) < text.IndexOf("Layer 1", StringComparison.Ordinal)),
            ("the numbers wait behind their key", root.SummaryView.ShowsNumbers && root.SummaryView.Settled),
            ("the ending and the stamp can be heard", new[] { UiCue.LastTrainLeaves, UiCue.WokeUp, UiCue.Stamp, UiCue.NewBest }.All(cues.Contains)),
            ("a missing, broken or unreadable records file never hurts", BrokenRecordsAreHarmless()),
        };
        RemoveChild(root);
        root.QueueFree();
        return checks;
    }

    /// <summary>The same moment happens to the Projection farthest from the middle of the screen and then to the nearest: only the second may be heard.</summary>
    private bool OnlyWhoIsOnScreenIsHeard()
    {
        var board = App.Of(this).Sound;
        var middle = GetViewport().GetCanvasTransform().AffineInverse() * GetViewport().GetVisibleRect().GetCenter();
        var byDistance = _root.World.State.Npcs.OrderBy(n => Palette.ToPixels(n.Position).DistanceTo(middle)).ToList();
        var noticed = _events.OfType<AnomalyNoticed>().Last();
        var heard = new List<int>();
        _root.World.State.Dream.BlackoutRemaining = 0;
        foreach (var npc in new[] { byDistance[^1], byDistance[0] })
        {
            board.StopEffects();
            board._Process(10); // whatever is still in the way of playing it again has passed
            var before = board.Played[(int)SoundId.Noticed] + board.Played[(int)SoundId.Alarm] + board.Played[(int)SoundId.DutyBell];
            _root.Bus.Publish(noticed with { NpcId = npc.Id });
            _root.Bus.Publish(new AlarmRaised(0, npc.Id, npc.Id, 0.1f, 0.5f));
            _root.Bus.Publish(new DutyRequested(0, npc.Id, 5f));
            heard.Add(board.Played[(int)SoundId.Noticed] + board.Played[(int)SoundId.Alarm] + board.Played[(int)SoundId.DutyBell] - before);
        }

        // The train: silent while its platform is out of sight, heard once the camera is there.
        var camera = GetViewport().GetCamera2D();
        foreach (var at in new[] { new Vector2(0, 2000), _root.Train.Zone.GetCenter() })
        {
            board.StopEffects();
            board._Process(10);
            camera.GlobalPosition = at;
            camera.ResetSmoothing();
            camera.ForceUpdateScroll();
            var before = board.Played[(int)SoundId.TrainArriving] + board.Played[(int)SoundId.TrainDoors];
            _root.Bus.Publish(new TrainArriving(0));
            _root.Bus.Publish(new TrainDoorsMoved(0, true));
            heard.Add(board.Played[(int)SoundId.TrainArriving] + board.Played[(int)SoundId.TrainDoors] - before);
        }

        return heard is [0, 3, 0, 2];
    }

    private static bool BrokenRecordsAreHarmless()
    {
        const string path = "user://records-smoke-test.json";
        var file = ProjectSettings.GlobalizePath(path);
        var broken = System.IO.Path.ChangeExtension(file, ".broken.json");
        try
        {
            var ok = RecordsFile.Load(path) == DreamRecords.Empty; // missing
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file)!);
            foreach (var text in new[] { "", "{ \"overall\": ", "\0\0\0", "[1, 2]" })
            {
                System.IO.File.WriteAllText(file, text);
                ok &= RecordsFile.Load(path).Overall is null && System.IO.File.ReadAllText(broken) == text;
            }

            RecordsFile.Save(DreamRecords.Empty.WithOverall(null, 342, "wary").Records, path); // over a broken one
            return ok && RecordsFile.Load(path).Overall == new BestResult(342, null);
        }
        finally
        {
            System.IO.File.Delete(file);
            System.IO.File.Delete(broken);
        }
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
            ("completed the mission", _events.OfType<MissionCompleted>().Count() == 1),
            ("end-of-level summary was showing, offering the way down", _summaryAtMissionEnd && _summaryText.Contains("layer 1 of 3") && _summaryText.Contains("Enter")),
            ("the summary gave the dream's verdict and what it carries below", _summaryText.Contains("“The dream") && _summaryText.Contains("Below:")),
            ("the descent carried that verdict into layer 2", world.State.Layer.Carry is not null && world.State.Layer.History.Count == 1 && world.State.Layer.History[0].Verdict == world.State.Layer.Carry),
            ("HUD showed the layer", _layerHudBefore.StartsWith("Layer 1/3")),
            ("descended into layer 2 through the scene", world.State.Layer.Number == 2 && _events.OfType<LayerChanged>().Any(c => c is { ToLayer: 2, KickedOut: false })),
            ("layer 2 is a fresh, bigger town on a restarted mission", world.State.Everyone.Count() > _projectionsOnSurface && !world.State.Mission.Completed && world.State.Mission.StepIndex == 0),
            ("summary gone, HUD shows layer 2 and its first goal", !_root.SummaryView.Showing && _root.Hud.LayerText.StartsWith("Layer 2/3") && _root.Hud.MissionText.Contains("1/5")),
            ("the views drew the new town and its look", _root.Actors.DrawCount > _drawsAtDescent && _root.Distortion.Depth > 0),
            ("signs at the counter, the kitchen door and the station", new[] { "ORDER", "STAFF ONLY", "STATION" }.All(t => _root.Signs.Signs.Any(s => s.Text == t))),
            ("the cones drew into the dusk's light mask", _root.Actors.LightDrawCount > 0),
            ("the dusk turned towards layer 2's cold blue", _root.Dusk.Ambient.Z > Palette.Dusk(1).Ambient.B + 0.01f),
            ("the readout saw watchers and a noticed act", _sawWatched && _sawPulse),
            ("awareness overlay and screen-edge indicator drew", _root.Awareness.DrawCount > 0 && _root.Vignette.PeakStrength > 0),
            ("role views drew, and without a role there is no badge", _root.RoleView.DrawCount > 0 && !_root.Hud.Badge.Visible && _root.Roles.Role is null),
            ("the breath bar drained while running", _sawBreathSpent),
            ("a hostile dream says that nothing can be finished", _sawHostileLine),
            ("a collapse blacked the screen out", _sawBlackout),
            ("the blackout said what turned the dream, and its hint", _sawHint),
            ("H far from any hiding place marked the nearest one while calm", _pointedOutWhileCalm),
            ("the status panel never lay on a marked hiding place", !_statusOnSpot),
            ("a toast worth keeping was not pushed out by newer ones", _root.Hud.ShowsToast("news") && _root.Hud.ShowsToast("chatter 4") && !_root.Hud.ShowsToast("chatter 0")),
            ("an arrow pointed to the goal while it was off screen", _sawGoalMarker),
            ("a hiding place nearby stood out while hostile", _sawMarkedSpot),
            ("HUD shows the mission", _root.Hud.MissionText.Contains("The Briefcase")),
            ("the scene's recording replays to the identical state", ReplayMismatches().Count == 0),
        };

        checks.Add(("somebody (or the train) off the screen is never heard, on it they are", OnlyWhoIsOnScreenIsHeard()));
        checks.AddRange(TheWayOut());
        var played = App.Of(this).Sound.Played;
        var silent = new[]
        {
            SoundId.WalkWood, SoundId.WalkStone, SoundId.RunWood, SoundId.RunStone, SoundId.Noticed, SoundId.Collapse, SoundId.Hide, SoundId.Refused, SoundId.ItemTaken,
            SoundId.StepDone, SoundId.GameStart, SoundId.GameWin, SoundId.LayerChange, SoundId.TrainLeaving, SoundId.Stamp, SoundId.NewBest, SoundId.WakingUp,
        }.Where(id => played[(int)id] == 0).ToList();
        checks.Add(($"what happened was heard{(silent.Count > 0 ? ", but not " + string.Join(", ", silent) : "")}", silent.Count == 0));
        foreach (var m in _runner.Messages) GD.Print($"  script: {m}");
        foreach (var d in ReplayMismatches()) GD.Print($"  replay: {d}");
        foreach (var (name, ok) in checks) GD.Print($"  [{(ok ? "x" : " ")}] {name}");
        GD.Print($"  simulated {world.TimeSeconds:0.0} s in {_frames} frames; {world.State.Log.Count} log records; {world.Recorder?.Commands.Count ?? 0} commands recorded");
        var failed = checks.Where(c => !c.Ok).Select(c => c.Name).ToList();
        if (failed.Count == 0)
        {
            GD.Print("SMOKE TEST PASSED");
            App.Of(this).Quit(0);
        }
        else
        {
            GD.PrintErr($"SMOKE TEST FAILED: {string.Join("; ", failed)}");
            App.Of(this).Quit(1);
        }
    }
}
