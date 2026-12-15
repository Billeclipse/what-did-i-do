using Godot;
using Wdid.Core.Scripting;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Developer tool for the art update (needs a real display; not part of godot-check.sh): runs the real game scene in
/// scripted mode (seed 7) and saves frames at the game's own zoom rule as <c>&lt;shot&gt;-&lt;height&gt;p.png</c>.
/// <c>--set g1</c> (the world): café, station, platform without and with the train, Tab overview, kitchen with the cabinet
/// open. <c>--set g2</c> (the people, default): café crowd, kitchen with the chef, station with the ticket inspector, the
/// player in each uniform, Tab overview. Run it once per window size:
/// <c>godot --path godot --resolution 1920x1080 res://Tests/WorldShots.tscn [-- --set g1|g2] [--out &lt;dir&gt;]</c>.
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

    private ScriptRunner Start(string script)
    {
        if (_root is not null)
        {
            RemoveChild(_root);
            _root.QueueFree();
        }

        _root = GD.Load<PackedScene>("res://Scenes/Main.tscn").Instantiate<GameRoot>();
        _root.ScriptedMode = true;
        _root.Seed = 7;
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
