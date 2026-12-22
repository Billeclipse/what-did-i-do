using Godot;
using Wdid.Core.Commands;
using Wdid.Core.Scripting;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Developer tool for the art update (needs a real display; not part of godot-check.sh): runs the real game scene in
/// scripted mode (seed 7) and saves frames at the game's own zoom rule as <c>&lt;shot&gt;-&lt;height&gt;p.png</c>.
/// <c>--set g1</c> (the world): café, station, platform without and with the train, Tab overview, kitchen with the cabinet
/// open. <c>--set g2</c> (the people, default): café crowd, kitchen with the chef, station with the ticket inspector, the
/// player in each uniform, Tab overview. <c>--set g3</c> (signals and mood): the same moment and spot in layers 1, 2
/// and 3, the café crowd round the player, a shock with its alarm lines, a hostile chase. <c>--set g4</c> (UI skin): HUD in play,
/// toasts, a mini-game, the verdict, the hostile chase in the kitchen door (G3's moment), layer 2 watched. <c>--set p2</c>
/// (hints): one hint per step, marked hiding places, a refused change, the cabinet resisting, the hunters. Run it once per
/// window size:
/// <c>godot --path godot --resolution 1920x1080 res://Tests/WorldShots.tscn [-- --set g1|g2|g3|g4|p2] [--out &lt;dir&gt;]</c>.
/// </summary>
public sealed partial class WorldShots : Node
{
    private GameRoot _root = null!;
    private string _out = "";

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

            DirAccess.MakeDirRecursiveAbsolute(_out);
            if (set == "g1") await World();
            else if (set == "g3") await Signals();
            else if (set == "g4") await Interface();
            else if (set == "p2") await Hints();
            else await People();
            GD.Print("WORLD SHOTS DONE");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError($"World shots failed: {ex}");
            GetTree().Quit(1);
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
        // Three losses without ever hiding: the riddle, the clearer line, the plain one.
        Start("res://Tests/smoke_script.json");
        for (var step = 1; step <= 3; step++)
        {
            while (_root.World.State.Dream.BlackoutRemaining > 0) _root.Step();
            foreach (var npc in _root.World.State.Npcs) npc.Suspicion = 1f;
            _root.World.State.Dream.AttackPressure = 100;
            _root.Step();
            if (_root.World.State.Dream.Hint is null) throw new InvalidOperationException($"loss {step} gave no hint");
            await Shot($"hint-{step}", At("player"));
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

    private void Play(ScriptRunner runner, Func<bool> until)
    {
        while (!until() && !runner.Done && _root.World.TimeSeconds < 300)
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
        for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var image = GetViewport().GetTexture().GetImage();
        var path = $"{_out}/{name}-{GetWindow().Size.Y}p.png";
        image.SavePng(path);
        GD.Print($"Saved {path} ({image.GetWidth()}x{image.GetHeight()}, zoom {zoom:0.###})");
        camera.QueueFree();
    }
}
