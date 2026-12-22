using Godot;
using Wdid.Core.Commands;
using Wdid.Core.Scripting;
using Wdid.Core.Systems;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Developer tool for the art update (needs a real display; not part of godot-check.sh): runs the real game scene in
/// scripted mode (seed 7) and saves frames at the game's own zoom rule as <c>&lt;shot&gt;-&lt;height&gt;p.png</c>.
/// <c>--set g1</c> (the world): café, station, platform without and with the train, Tab overview, kitchen with the cabinet
/// open. <c>--set g2</c> (the people, default): café crowd, kitchen with the chef, station with the ticket inspector, the
/// player in each uniform, Tab overview. <c>--set g3</c> (signals and mood): the same moment and spot in layers 1, 2
/// and 3, the café crowd round the player, a shock with its alarm lines, a hostile chase. <c>--set g4</c> (UI skin): HUD in play,
/// toasts, a mini-game, the verdict, the hostile chase in the kitchen door (G3's moment), layer 2 watched. <c>--set p2</c>
/// (hints): the two hints about one cause, marked hiding places, a refused change, the cabinet resisting, the hunters.
/// <c>--set p2.1</c>: the loss screen of each cause P2.1 added, H pressed too far away, the hostile panel beside a marked bush, the arrow to the goal.
/// <c>--set v1</c>: the train arriving, opening its doors and leaving, a player set down, the layer screen, the ending step by
/// step, the final screen (of <c>careful-layers.json</c> and of playtest 5). <c>--set v1-movie</c>: the last hand-over and the whole
/// ending in real time, for <c>--write-movie</c>. <c>--set r5</c>: title, options and pause menu (saved as JPEG, the title is a painting).
/// <c>--set r5-movie</c>: about 75 s with sound for <c>--write-movie</c>: title, careful play, noticed and chased, a collapse, the train, the stamp.
/// <c>--set m1-movie</c>: the music in about 85 s: title, careful play, a chase and calm again, all three layers, the final screen, and a chase with the music off.
/// <c>--set start-movie</c>: where the songs begin, in 45 s: title, start, chase, calm, layer 2.
/// <c>--set trailer-movie --clip &lt;name&gt;</c>: one clip for the trailer, 5-10 s, effects without music; the names are in
/// <see cref="TrailerClip"/>, and what lies outside the two printed frames is lead-in to cut off. Run it once per window size:
/// <c>godot --path godot --resolution 1920x1080 res://Tests/WorldShots.tscn [-- --set g1|g2|g3|g4|p2|p2.1|v1|r5] [--out &lt;dir&gt;]</c>.
/// </summary>
public sealed partial class WorldShots : Node
{
    private GameRoot _root = null!;
    private string _out = "";
    private ScriptRunner _live = null!; // what Live plays

    public override async void _Ready()
    {
        try
        {
            var set = "g2";
            var args = OS.GetCmdlineUserArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--set") set = args[i + 1];
            }

            _out = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../docs/screenshots/" + set;
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--out") _out = args[i + 1];
            }

            App.Of(this).Rehearsal = true;
            if (!set.EndsWith("movie")) DirAccess.MakeDirRecursiveAbsolute(_out);
            if (set == "g1") await World();
            else if (set == "g3") await Signals();
            else if (set == "g4") await Interface();
            else if (set == "p2") await Hints();
            else if (set == "p2.1") await Losses();
            else if (set == "v1") await TrainAndEnding();
            else if (set == "v1-movie") await EndingMovie();
            else if (set == "r5") await Menus();
            else if (set == "r5-movie") await SoundMovie();
            else if (set == "m1-movie") await MusicMovie();
            else if (set == "start-movie") await StartMovie();
            else if (set == "trailer-movie") await TrailerClip(args[Array.IndexOf(args, "--clip") + 1]);
            else await People();
            GD.Print("WORLD SHOTS DONE");
            App.Of(this).Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError($"World shots failed: {ex}");
            App.Of(this).Quit(1);
        }
    }

    private async Task World()
    {
        var runner = Start("res://Tests/smoke_script.json");
        Play(runner, () => _root.World.TimeSeconds >= 1.5);
        await Shot("cafe", Tile(9, 8.5f));
        await Shot("station", Tile(37, 9));
        await Shot("platform-empty", Tile(37, 3));
        await Shot("overview", Vector2.Zero, overview: true);
        Play(runner, () => _root.World.State.Props.Exists(p => p.Unlocked)); // the kitchen with its cabinet open
        await Shot("kitchen", Tile(16, 3.5f));
        Play(runner, () => _root.World.State.Mission.TrainPresent);
        if (_root.World.State.Mission.TrainPresent) await Shot("platform-train", Tile(37, 3));
        else GD.PushWarning("The train never arrived in the smoke script; no platform-train shot.");
    }

    private async Task People()
    {
        var runner = Start("res://Tests/smoke_script.json");
        Play(runner, () => _root.World.TimeSeconds >= 4);
        await Shot("cafe-crowd", Tile(9, 9));
        await Shot("kitchen-chef", At("chef"));
        await Shot("station-inspector", At("gate_guard"));
        await Shot("overview", Vector2.Zero, overview: true);
        await Uniform("waiter", "chaotic-role.json");
        await Uniform("conductor", "conductor-role.json");
    }

    private async Task Signals()
    {
        for (var layer = 1; layer <= 3; layer++)
        {
            var runner = Start("res://Tests/smoke_script.json", layer);
            Play(runner, () => _root.World.TimeSeconds >= 4);
            await Shot($"layer{layer}", Tile(26, 11)); // café, alley and station in one frame
        }

        var cafe = Start("res://Tests/smoke_script.json");
        Play(cafe, () => _root.World.TimeSeconds >= 4);
        await Shot("cafe-crowd-player", At("player"));

        var chaos = Start(Script("chaotic.json"));
        Play(chaos, () => _root.Notice.PulseShocked && _root.Notice.PulseTick == _root.World.State.Tick - 1 && _root.Notice.AlarmTick == _root.Notice.PulseTick);
        if (!_root.Notice.PulseShocked) throw new InvalidOperationException("chaotic.json never shows a shock with an alarm");
        await Shot("shock-alarm", At("player"));

        Play(chaos, Chased);
        if (!Chased()) throw new InvalidOperationException("chaotic.json never shows a hostile chase");
        await Shot("hostile-chase", At("player"));
    }

    private async Task Interface()
    {
        var smoke = Start("res://Tests/smoke_script.json");
        Play(smoke, () => _root.World.TimeSeconds >= 4);
        await Shot("hud-play", At("player"));
        Play(smoke, () => _root.Overlay.Showing);
        if (!_root.Overlay.Showing) throw new InvalidOperationException("the smoke script never shows a mini-game");
        await Shot("minigame", At("player"));
        Play(smoke, () => _root.SummaryView.Showing);
        if (!_root.SummaryView.Showing) throw new InvalidOperationException("the smoke script never reaches the verdict");
        await Shot("verdict", At("player"));

        var chaos = Start(Script("chaotic.json"));
        Play(chaos, () => _root.Notice.PulseShocked && _root.Notice.PulseTick == _root.World.State.Tick - 1 && _root.Notice.AlarmTick == _root.Notice.PulseTick);
        await Shot("toasts", At("player"));
        Play(chaos, Chased);
        if (!Chased()) throw new InvalidOperationException("chaotic.json never shows a hostile chase");
        await Shot("kitchen-chase", At("player"));

        var deeper = Start("res://Tests/smoke_script.json", 2);
        Play(deeper, () => _root.Notice.Watchers > 0 && Wdid.Core.Simulation.NoticeReadout.Severity(_root.Notice.WorstWatcherMood) >= Wdid.Core.Simulation.NoticeReadout.Severity(Wdid.Core.State.NpcMood.Uneasy));
        if (_root.Notice.Watchers == 0) throw new InvalidOperationException("layer 2 never shows an uneasy watcher");
        await Shot("layer2-watched", At("player"));
    }

    private async Task Hints()
    {
        // Two losses without ever hiding: the nudge, then the plain rule.
        Start("res://Tests/smoke_script.json");
        for (var step = 1; step <= 2; step++)
        {
            while (_root.World.State.Dream.BlackoutRemaining > 0) _root.Step();
            await Lose($"hint-{step}");
        }

        // A real chase, moved to the street by the phone booth (no script flees that way).
        var chaos = Start(Script("chaotic.json"));
        Play(chaos, Chased);
        if (!Chased()) throw new InvalidOperationException("chaotic.json never shows a hostile chase");
        _root.World.State.Player.Position = new Wdid.Core.Geometry.GridPos(21, 16).Center;
        _root.Step();
        await Shot("marked-spots", At("player"));

        Start("res://Tests/smoke_script.json");
        await Act("uniform-refused", 3, 2, new InteractCommand(), 6);
        Start("res://Tests/smoke_script.json", 2);
        await Act("cabinet-resists", 17, 2, new BendCommand(), 3);

        Start("res://Tests/smoke_script.json", 3);
        foreach (var id in new[] { "station_guard", "kitchen_door_watcher" })
        {
            var hunter = _root.World.State.Npcs.Find(n => n.Id == id)!;
            while (_root.World.TimeSeconds < 120 && !(hunter.Waiting && _root.World.Context.Lookup.Npcs[id].Routine[hunter.RoutineIndex].Inspect is not null)) _root.Step();
            await Shot("hunter-" + id.Replace('_', '-'), At(id));
        }
    }

    /// <summary>The town turns on the player and catches them at once; shows what the dream says about it.</summary>
    private async Task Lose(string name, string? cause = null)
    {
        string? given = null;
        void Listen(Wdid.Core.Events.IWorldEvent e) { if (e is Wdid.Core.Events.DreamHint h) given = h.Cause; }
        _root.Bus.Subscribe(Listen);
        foreach (var npc in _root.World.State.Npcs) npc.Suspicion = 1f;
        _root.World.State.Dream.AttackPressure = 100;
        _root.Step();
        if (given is null || (cause is not null && given != cause)) throw new InvalidOperationException($"{name}: the hint was about '{given}', not '{cause}'");
        await Shot(name, At("player"));
    }

    private async Task Losses()
    {
        // Each loss follows the real act, done in front of the town.
        await LossAfter("no_ticket", null, 40, 7, () => { }, new MoveCommand(new Wdid.Core.Geometry.Vec2(0, -1)), new JumpCommand());
        await LossAfter("cut_queue", null, 9, 9, () => { }, new InteractCommand());
        await LossAfter("wrong_uniform", "waiter", 30, 17, () => _root.World.State.Player.Position = new Wdid.Core.Geometry.GridPos(33, 11).Center);

        Start("res://Tests/smoke_script.json");
        await Act("hide-too-far", 21, 15, new HideCommand(), 8);

        // A real chase, moved to where the bush lies under the status panel's usual place.
        var chaos = Start(Script("chaotic.json"));
        Play(chaos, Chased);
        _root.World.State.Player.Position = new Wdid.Core.Geometry.GridPos(25, 16).Center;
        _root.Step();
        await Shot("hostile-panel", At("player"));

        var smoke = Start("res://Tests/smoke_script.json");
        Play(smoke, () => _root.World.Context.CurrentStep.Id == "catch_train" && _root.World.State.Player.Position.Y > 13 && _root.World.State.Player.Position.X > 22);
        await Shot("goal-arrow", At("player"));
    }

    private TrainPhase TrainIs(float from = 0f)
    {
        var (phase, progress) = TrainTraffic.Of(_root.World.Config.Mission.Train, _root.World.State.Mission);
        return progress >= from ? phase : TrainPhase.Away;
    }

    /// <summary>Plays careful-layers.json up to the last tick before the dream is won, or through <paramref name="layers"/> layers.</summary>
    private ScriptRunner PlayDown(int layers)
    {
        var runner = Start(Script("careful-layers.json"));
        Play(runner, () => _root.World.State.Layer.Number == layers && _root.World.State.Mission.Completed, 1200);
        if (!_root.World.State.Mission.Completed) throw new InvalidOperationException("careful-layers.json no longer wins");
        return runner;
    }

    private async Task TrainAndEnding()
    {
        var platform = Tile(37, 5);
        var runner = Start("res://Tests/smoke_script.json");
        Play(runner, () => TrainIs(0.45f) == TrainPhase.Arriving);
        await Shot("train-arriving", platform);
        Play(runner, () => TrainIs(0.92f) == TrainPhase.Arriving);
        await Shot("train-doors", platform);
        Play(runner, () => TrainIs() == TrainPhase.Standing);
        await Shot("train-standing", platform);
        // Somebody still in it when it has to go.
        _root.World.State.Player.Position = new Wdid.Core.Geometry.GridPos(38, 2).Center;
        _root.World.State.Dream.IsHostile = true;
        _root.World.State.Mission.TrainTimer = 0.01f;
        for (var i = 0; i < 4; i++) _root.Step();
        await Shot("set-down", platform);
        while (TrainIs(0.75f) != TrainPhase.Leaving) _root.Step();
        await Shot("train-leaving", platform);

        PlayDown(1);
        _root.SummaryView.Advance(10);
        await Shot("layer-screen", At("player"));
        _root.SummaryView.ToggleNumbers();
        await Shot("layer-screen-numbers", At("player"));

        PlayDown(3);
        foreach (var (name, at) in new[] { ("ending-1-leaving", 1.5f), ("ending-2-breaking", 3f), ("ending-3-rising", 3.9f), ("ending-4-dusk", 4.7f), ("ending-5-woke-up", 7f) })
        {
            _root.Ending.Advance(at - _root.Ending.Seconds);
            await Shot(name, platform);
        }

        _root.Ending.Advance(10);
        _root.SummaryView.Advance(10);
        await Shot("final-screen", platform);
        _root.SummaryView.ToggleNumbers();
        await Shot("final-screen-numbers", platform);

        // The run a person played, on the same screen.
        var path = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../playtests/2026-12-22c/run-2026-12-22_02-53-15.json";
        var recording = Wdid.Core.Recording.RunRecording.Load(path);
        var world = Wdid.Core.Recording.ReplayRunner.CreateWorld(Wdid.Core.Recording.RecordedData.Find(path, recording, _root.World.LoadedConfig)!, recording);
        var replay = new Wdid.Core.Recording.ReplayRunner(world, recording);
        while (!replay.Finished) { replay.BeforeTick(); world.Tick(); }
        var (result, records) = RunResult.Of(world, Wdid.Core.Summary.DreamRecords.Empty.WithLayer(world.LoadedConfig.Verdicts, 1, 80, "curious").Records, new());
        var stats = Wdid.Core.Summary.RunStats.Of(result.Descent!, world.State.Log);
        var words = _root.World.LoadedConfig;
        _root.SummaryView.Show(result with { Title = Wdid.Core.Summary.RunWords.TitleFor(words, stats), Goal = Wdid.Core.Summary.RunWords.NextGoal(words, records.Overall) });
        _root.SummaryView.Advance(10);
        GD.Print($"Playtest 5: {string.Join(", ", stats.Select(s => $"{s.Key} {s.Value:0.#}"))}");
        await Shot("final-screen-playtest5", platform);
    }

    private async Task EndingMovie()
    {
        PlayDown(3);
        for (var after = 0; after < 120;)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            var delta = (float)GetProcessDeltaTime(); // fixed by --fixed-fps while a movie is written
            if (_root.Ending.Playing) _root.Ending.Advance(delta);
            else after++;
        }
    }

    private async Task Menus()
    {
        var title = GD.Load<PackedScene>("res://Scenes/Title.tscn").Instantiate<TitleScreen>();
        AddChild(title);
        await Save("title-first-run", "jpg");
        title.ShowBest(new Wdid.Core.Summary.DreamRecords { Overall = new Wdid.Core.Summary.BestResult(342, "wary") });
        await Save("title", "jpg");
        title.OpenOptions();
        await Save("title-options", "jpg");
        RemoveChild(title);
        title.QueueFree();

        var runner = Start("res://Tests/smoke_script.json");
        Play(runner, () => _root.World.TimeSeconds >= 4);
        ProcessMode = ProcessModeEnum.Always;
        _root.ProcessMode = ProcessModeEnum.Pausable;
        for (var i = 0; i < 30; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame); // the camera arrives
        _root.Pause.Open();
        await Save("pause", "jpg");
        _root.Pause.OpenOptions();
        await Save("pause-options", "jpg");
    }

    /// <summary>The title, somebody moving through its menu, and the choice to start.</summary>
    private async Task TitleClip()
    {
        var sound = App.Of(this).Sound;
        sound.Finish();
        while (!sound.Music.Loaded) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        var title = GD.Load<PackedScene>("res://Scenes/Title.tscn").Instantiate<TitleScreen>();
        AddChild(title);
        await Seconds(5.5f);
        foreach (var key in new[] { Key.Down, Key.Down, Key.Up, Key.Up })
        {
            foreach (var pressed in new[] { true, false })
            {
                Input.ParseInputEvent(new InputEventKey { Keycode = key, PhysicalKeycode = key, Pressed = pressed });
                await Seconds(0.25f);
            }
        }

        sound.Play(SoundId.MenuSelect);
        await Seconds(0.4f);
        RemoveChild(title);
        title.QueueFree();
    }

    private async Task EndingClip()
    {
        while (_root.Ending.Playing)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            _root.Ending.Advance((float)GetProcessDeltaTime());
        }
    }

    private async Task SoundMovie()
    {
        await TitleClip();
        await Live("careful-layers.json", 0, 13); // careful: into the café, the queue
        await Live("human.json", 11, 22.5); // noticed, the dream turns, chased into the phone booth
        await Live("chaotic.json", 16.5, 24.5); // stays put until it collapses
        await Live("chaotic-role.json", 91.5, 96.1); // waits on the platform for the train
        await Live("careful-layers.json", 174.5, 400); // the last hand-over
        await EndingClip();
        await Seconds(6);
    }

    private async Task MusicMovie()
    {
        await TitleClip();
        await Live("careful-layers.json", 0, 8); // the title's song goes on
        await Live("human.json", 11.5, 35.5); // noticed, chased, hidden, calm again
        await Live("careful-layers.json", 53, 60.5); // down to layer 2
        await Live("careful-layers.json", 118.5, 126); // down to layer 3
        await Live("careful-layers.json", 184, 400); // the last hand-over
        await EndingClip();
        await Seconds(8.5f); // waking up rings out, then the first song again
        var app = App.Of(this);
        app.Change(app.Settings with { MusicMuted = true });
        await Live("human.json", 13, 21); // the game's own sounds alone
    }

    private async Task TrailerClip(string clip)
    {
        var app = App.Of(this);
        app.Change(app.Settings with { MusicMuted = true });
        app.Sound.Finish();
        var (script, from, to) = clip switch
        {
            "02-cafe" => ("careful-layers.json", 2.0, 10.0),
            "03-noticed" => ("human.json", 8.0, 15.5),
            "04-disguise" => ("careful-role.json", 5.0, 13.0),
            "05-chase" => ("human.json", 15.0, 21.5),
            "06-hiding" => ("human.json", 20.2, 28.0),
            "07-train" => ("chaotic-role.json", 90.0, 96.0),
            "08-layer-2" => ("careful-layers.json", 55.0, 63.0),
            "09-layer-3" => ("careful-role-layers.json", 105.0, 113.0),
            "10-waking-up" or "11-final-stamp" => ("careful-layers.json", 185.0, 400.0),
            _ => ("", 0.0, 0.0),
        };
        if (script.Length == 0) // the title
        {
            GD.Print($"CLIP FROM {Engine.GetProcessFrames() + 20}");
            await TitleClip();
        }
        else
        {
            await Live(script, from - 2, from); // the beds fade in and the camera arrives
            if (clip != "11-final-stamp") GD.Print($"CLIP FROM {Engine.GetProcessFrames()}");
            await Live(null, from, to);
            if (_root.Ending.Playing && clip == "10-waking-up") await EndingClip();
            else if (_root.Ending.Playing)
            {
                _root.Ending.Advance(30);
                GD.Print($"CLIP FROM {Engine.GetProcessFrames() + 1}");
                await Seconds(7);
            }
        }

        GD.Print($"CLIP TO {Engine.GetProcessFrames()}");
    }

    private async Task StartMovie()
    {
        await TitleClip();
        await Live("careful-layers.json", 0, 5); // the title's song goes on
        await Live("human.json", 11.5, 35.5); // noticed, chased, hidden, calm again
        await Live("careful-layers.json", 53, 61); // down to layer 2
    }

    /// <summary>Winds a script forward in silence (or goes on with the one that plays, for null), then plays it in real time with its sound until it ends, the dream is won or the time is up.</summary>
    private async Task Live(string? script, double from, double to)
    {
        var sound = App.Of(this).Sound;
        if (script is not null) await WindTo(script, from);
        var runner = _live;
        var tick = (float)_root.World.TickSeconds;
        for (var waiting = 0f; !runner.Done && !_root.World.DreamWon && _root.World.TimeSeconds < to;)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            for (waiting += (float)GetProcessDeltaTime(); waiting >= tick && !_root.World.DreamWon; waiting -= tick)
            {
                runner.BeforeTick();
                _root.Step();
            }

            _root.ScriptedAlpha = Math.Min(1f, waiting / tick);
        }

        _root.ScriptedAlpha = 1f;
        GD.Print($"{script}: {from:0.0}-{_root.World.TimeSeconds:0.0} s, sounds so far: {sound.Played.Sum()}");
    }

    private async Task WindTo(string script, double from)
    {
        var sound = App.Of(this).Sound;
        _live = Start(Script(script));
        _root.Records = new Wdid.Core.Summary.DreamRecords { Overall = new Wdid.Core.Summary.BestResult(342, "wary") }; // so that the end can be a new best
        sound.Silent = true;
        Play(_live, () => _root.World.TimeSeconds >= from);
        for (var i = 0; i < 3; i++) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
        GetViewport().GetCamera2D().ResetSmoothing();
        sound.Silent = false;
    }

    private async Task Seconds(float seconds)
    {
        for (var passed = 0f; passed < seconds; passed += (float)GetProcessDeltaTime()) await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task LossAfter(string cause, string? role, int x, int y, Action act, params ICommand[] commands)
    {
        Start("res://Tests/smoke_script.json");
        _root.Step();
        _root.World.State.Player.RoleId = role;
        _root.World.State.Player.Position = new Wdid.Core.Geometry.GridPos(x, y).Center;
        _root.Step();
        act();
        foreach (var command in commands) _root.World.Enqueue(command);
        for (var i = 0; i < 14; i++) _root.Step();
        await Lose("loss-" + cause.Replace('_', '-'), cause);
    }

    /// <summary>Stands the player on a tile, presses one key and shows what it looks like a few ticks later.</summary>
    private async Task Act(string name, int x, int y, ICommand command, int ticksLater)
    {
        _root.Step();
        _root.World.State.Player.Position = new Wdid.Core.Geometry.GridPos(x, y).Center;
        for (var i = 0; i < 20; i++) _root.Step(); // let the town notice the arrival first
        _root.World.Enqueue(command);
        for (var i = 0; i < ticksLater; i++) _root.Step();
        await Shot(name, At("player"));
    }

    /// <summary>A hostile Projection that sees the player within six tiles, the player in the open.</summary>
    private bool Chased()
    {
        var p = _root.World.State.Player;
        return !p.Hidden && _root.World.State.Npcs.Exists(n => n.Mood == Wdid.Core.State.NpcMood.Hostile && n.SeesPlayer
            && Wdid.Core.Geometry.Vec2.Distance(n.Position, p.Position) < 6);
    }

    private static string Script(string file) => ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../scripts/" + file;

    /// <summary>Plays a role script until the player wears <paramref name="role"/> in the open, then frames the player.</summary>
    private async Task Uniform(string role, string script)
    {
        var path = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../scripts/" + script;
        var runner = Start(path);
        Play(runner, () => _root.World.State.Player.RoleId == role && !_root.World.State.Player.Hidden && !_root.Roles.Changing);
        if (_root.World.State.Player.RoleId != role) throw new InvalidOperationException($"{script} never shows the {role} uniform in the open");
        var walkFrom = _root.World.TimeSeconds;
        Play(runner, () => _root.World.TimeSeconds > walkFrom + 1.5 && _root.Actors.Moved("player", _root.World.State.Player.Position)); // out of the spot, walking
        await Shot("player-" + role, At("player"));
    }

    private ScriptRunner Start(string script, int layer = 1)
    {
        if (_root is not null)
        {
            RemoveChild(_root);
            _root.QueueFree();
        }

        _root = GD.Load<PackedScene>("res://Scenes/Main.tscn").Instantiate<GameRoot>();
        _root.ScriptedMode = true;
        _root.Seed = 7;
        _root.StartLayer = layer;
        AddChild(_root);
        var json = script.StartsWith("res://", StringComparison.Ordinal) ? Godot.FileAccess.GetFileAsString(script) : System.IO.File.ReadAllText(script);
        return new ScriptRunner(_root.World, CommandScript.Parse(json));
    }

    private void Play(ScriptRunner runner, Func<bool> until, double limit = 300)
    {
        while (!until() && !runner.Done && _root.World.TimeSeconds < limit)
        {
            runner.BeforeTick();
            _root.Step();
        }
    }

    private static Vector2 Tile(float x, float y) => new Vector2(x, y) * Palette.Tile;

    private Vector2 At(string id)
    {
        if (id == "player") return _root.Actors.PixelPosition(id, _root.World.State.Player.Position);
        var npc = _root.World.State.Npcs.Find(n => n.Id == id) ?? throw new InvalidOperationException($"No Projection '{id}'");
        return _root.Actors.PixelPosition(id, npc.Position);
    }

    /// <summary>Puts a camera on <paramref name="target"/> (world pixels) with the game's zoom rule (or the overview fit) and saves the frame.</summary>
    private async Task Shot(string name, Vector2 target, bool overview = false)
    {
        var map = new Vector2(_root.World.Map.Width, _root.World.Map.Height) * Palette.Tile;
        var canvas = GetViewport().GetVisibleRect().Size;
        var zoom = overview ? Math.Min(canvas.X / map.X, canvas.Y / map.Y) : CameraRig.PlayZoom(GetWindow().Size.Y, canvas.Y);
        var camera = new Camera2D { Zoom = Vector2.One * zoom };
        camera.Position = CameraRig.Centre(target, map, canvas / zoom);
        _root.AddChild(camera);
        camera.MakeCurrent();
        await Save(name);
        camera.QueueFree();
    }

    private async Task Save(string name, string type = "png")
    {
        for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        var path = $"{_out}/{name}-{GetWindow().Size.Y}p.{type}";
        if (type == "jpg") image.SaveJpg(path, 0.9f);
        else image.SavePng(path);
        GD.Print($"Saved {path} ({image.GetWidth()}x{image.GetHeight()})");
    }
}
