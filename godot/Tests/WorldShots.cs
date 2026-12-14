using Godot;
using Wdid.Core.Scripting;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Developer tool for the art update's G1 (needs a real display; not part of godot-check.sh): runs the real game scene in
/// scripted mode and saves the world at the game's own zoom rule — café (cabinet locked), station, the platform without and
/// with the train, the Tab overview and the kitchen once the cabinet is open — as <c>&lt;place&gt;-&lt;height&gt;p.png</c>. Run it once per window size:
/// <c>godot --path godot --resolution 1920x1080 res://Tests/WorldShots.tscn [-- --out &lt;dir&gt;]</c>.
/// </summary>
public sealed partial class WorldShots : Node
{
    private GameRoot _root = null!;
    private string _out = "";

    public override async void _Ready()
    {
        try
        {
            _out = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../docs/screenshots/g1";
            var args = OS.GetCmdlineUserArgs();
            for (var i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "--out") _out = args[i + 1];
            }

            DirAccess.MakeDirRecursiveAbsolute(_out);
            _root = GD.Load<PackedScene>("res://Scenes/Main.tscn").Instantiate<GameRoot>();
            _root.ScriptedMode = true;
            _root.Seed = 7;
            AddChild(_root);
            var runner = new ScriptRunner(_root.World, CommandScript.Parse(Godot.FileAccess.GetFileAsString("res://Tests/smoke_script.json")));
            Play(runner, () => _root.World.TimeSeconds >= 1.5);

            await Shot("cafe", 9, 8.5f);
            await Shot("station", 37, 9);
            await Shot("platform-empty", 37, 3);
            await Shot("overview", 0, 0, overview: true);
            Play(runner, () => _root.World.State.Props.Exists(p => p.Unlocked)); // the kitchen with its cabinet open
            await Shot("kitchen", 16, 3.5f);
            Play(runner, () => _root.World.State.Mission.TrainPresent);
            if (_root.World.State.Mission.TrainPresent) await Shot("platform-train", 37, 3);
            else GD.PushWarning("The train never arrived in the smoke script; no platform-train shot.");
            GD.Print("WORLD SHOTS DONE");
            GetTree().Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError($"World shots failed: {ex}");
            GetTree().Quit(1);
        }
    }

    private void Play(ScriptRunner runner, Func<bool> until)
    {
        while (!until() && !runner.Done && _root.World.TimeSeconds < 300)
        {
            runner.BeforeTick();
            _root.Step();
        }
    }

    /// <summary>Puts a camera on tile (x, y) with the game's zoom rule (or the overview fit) and saves the frame.</summary>
    private async Task Shot(string name, float x, float y, bool overview = false)
    {
        var map = new Vector2(_root.World.Map.Width, _root.World.Map.Height) * Palette.Tile;
        var canvas = GetViewport().GetVisibleRect().Size;
        var zoom = overview ? Math.Min(canvas.X / map.X, canvas.Y / map.Y) : CameraRig.PlayZoom(GetWindow().Size.Y, canvas.Y);
        var camera = new Camera2D { Zoom = Vector2.One * zoom };
        camera.Position = CameraRig.Centre(new Vector2(x, y) * Palette.Tile, map, canvas / zoom);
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
