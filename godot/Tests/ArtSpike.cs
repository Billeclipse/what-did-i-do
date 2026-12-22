using Godot;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Presentation.Tests.Spike;

namespace Wdid.Presentation.Tests;

/// <summary>
/// Developer tool for the art update's G0 (docs/design-art.md; needs a real display, not --headless; not part of
/// godot-check.sh): plays a real Core run (a script, a seed) to a moment with a role worn and people uneasy, then renders
/// that state read-only with the Kenney packs into off-screen frames — option A (dusk, cones as light) and option B
/// (daylight, cones as overlays), at 1280×720 and 1920×1080, camera on the player — and saves PNGs to
/// docs/screenshots/art-spike. The S2/R3 marks are the game's own <see cref="AwarenessView"/> and <see cref="RoleView"/>.
/// No rules here, and nothing in the game's scenes uses it.
/// Usage: godot --path godot res://Tests/ArtSpike.tscn [-- --out &lt;dir&gt;] [--script &lt;file&gt;] [--seed N]
/// </summary>
public sealed partial class ArtSpike : Node
{
    private static readonly SpikeShot[] Shots =
    {
        new("a-dusk-1280x720-2x.png", 1280, 720, 1, Dusk: true, Roguelike: false),
        new("a-dusk-1920x1080-2x.png", 1920, 1080, 1, Dusk: true, Roguelike: false),
        new("b-day-1280x720-2x.png", 1280, 720, 1, Dusk: false, Roguelike: false),
        new("b-day-1920x1080-2x.png", 1920, 1080, 1, Dusk: false, Roguelike: false),
        new("c-day-1280x720-2x-roguelike-people.png", 1280, 720, 1, Dusk: false, Roguelike: true),
        new("d-day-1920x1080-3x.png", 1920, 1080, 1.5f, Dusk: false, Roguelike: false),
        new("e-dusk-1920x1080-3x.png", 1920, 1080, 1.5f, Dusk: true, Roguelike: false),
    };

    /// <summary>Layer 1's dusk: a warm, dimmed multiply (design-art A4).</summary>
    private static readonly Color DuskLayer1 = new(0.5f, 0.43f, 0.4f);

    private string _out = "";
    private string _script = "";
    private ulong _seed = 7;

    public override async void _Ready()
    {
        try
        {
            ParseArgs();
            DirAccess.MakeDirRecursiveAbsolute(_out);
            var bus = new EventBus();
            var world = World.CreateNew(GameDataLoader.LoadDefault(), _seed, bus);
            var notice = new NoticeReadout(world);
            var roles = new RoleReadout(world);
            PlayToMoment(world, notice, roles);

            var sheets = new SpikeSheets(
                SpikeSheet.Load("res://assets/roguelike-city/roguelikeCity_magenta.png", 17, 37),
                SpikeSheet.Load("res://assets/roguelike-indoor/roguelikeIndoor_transparent.png", 17, 27),
                SpikeSheet.Load("res://assets/roguelike-characters/roguelikeChar_transparent.png", 17, 54),
                SpikeSheet.Load("res://assets/rpg-urban-pack/tilemap_packed.png", 16, 27));
            foreach (var shot in Shots) await Render(shot, world, notice, roles, sheets);
            GD.Print("ART SPIKE DONE");
            App.Of(this).Quit(0);
        }
        catch (Exception ex)
        {
            GD.PushError($"Art spike failed: {ex}");
            App.Of(this).Quit(1);
        }
    }

    private void ParseArgs()
    {
        _out = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../docs/screenshots/art-spike";
        _script = ProjectSettings.GlobalizePath("res://").TrimEnd('/') + "/../scripts/chaotic-role.json";
        var args = OS.GetCmdlineUserArgs();
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "--out") _out = args[i + 1];
            if (args[i] == "--script") _script = args[i + 1];
            if (args[i] == "--seed") _seed = ulong.Parse(args[i + 1], System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Ticks the script until the player wears a role in plain sight with at least two uneasy-or-worse Projections
    /// within 12 tiles (every S2/R3 element has something to show), or 90 s at most.
    /// </summary>
    private void PlayToMoment(World world, NoticeReadout notice, RoleReadout roles)
    {
        var runner = new ScriptRunner(world, CommandScript.Load(_script));
        while (!runner.Done && world.TimeSeconds < 90)
        {
            runner.BeforeTick();
            world.Tick();
            notice.Update();
            roles.Update();
            var p = world.State.Player;
            var near = world.State.Npcs.Count(n => n.Mood != NpcMood.Friendly && Wdid.Core.Geometry.Vec2.Distance(n.Position, p.Position) < 12);
            if (p.RoleId is not null && !p.Hidden && near >= 2) break;
        }

        GD.Print($"Art spike moment: {System.IO.Path.GetFileName(_script)} seed {_seed}, t = {world.TimeSeconds:0.0} s, role {world.State.Player.RoleId ?? "none"}, player at {world.State.Player.Position}.");
    }

    private async Task Render(SpikeShot shot, World world, NoticeReadout notice, RoleReadout roles, SpikeSheets sheets)
    {
        var viewport = new SubViewport
        {
            Size = new Vector2I(shot.Width, shot.Height),
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always,
            CanvasItemDefaultTextureFilter = Viewport.DefaultCanvasItemTextureFilter.Nearest,
            Snap2DTransformsToPixel = true,
            Snap2DVerticesToPixel = true,
        };
        AddChild(viewport);
        RenderingServer.SetDefaultClearColor(new Color(0.07f, 0.07f, 0.1f));

        var actors = new ActorsView { Visible = false };
        viewport.AddChild(actors);
        actors.Bind(world, roles);
        var map = new SpikeMap();
        map.Bind(world, sheets.City, sheets.Indoor, sheets.Urban);
        viewport.AddChild(map);
        if (!shot.Dusk) AddCones(viewport, world, light: false);
        AddPeople(viewport, world, actors, roles, sheets, shot, player: false);
        if (shot.Dusk)
        {
            AddCones(viewport, world, light: false, dim: DuskLayer1);
            AddCones(viewport, world, light: true);
            AddCones(viewport, world, light: true, glow: true);
        }

        AddPeople(viewport, world, actors, roles, sheets, shot, player: true);
        var awareness = new AwarenessView();
        viewport.AddChild(awareness);
        awareness.Bind(world, actors, notice);
        var roleView = new RoleView();
        viewport.AddChild(roleView);
        roleView.Bind(world, actors, roles);

        var camera = new Camera2D { Zoom = new Vector2(shot.Zoom, shot.Zoom), Position = CameraCentre(world, shot) };
        viewport.AddChild(camera);
        camera.MakeCurrent();

        for (var i = 0; i < 4; i++) await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        var path = $"{_out}/{shot.File}";
        var error = viewport.GetTexture().GetImage().SavePng(path);
        if (error != Error.Ok) throw new InvalidOperationException($"Could not save {path}: {error}");
        GD.Print($"Saved {path}");
        viewport.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    /// <summary>The camera follows the player but never shows beyond the map; an axis the view covers whole is centred.</summary>
    private static Vector2 CameraCentre(World world, SpikeShot shot)
    {
        var mapSize = new Vector2(world.Map.Width, world.Map.Height) * Palette.Tile;
        var half = new Vector2(shot.Width, shot.Height) / shot.Zoom / 2;
        var at = Palette.ToPixels(world.State.Player.Position);
        float Axis(float p, float h, float size) => size <= h * 2 ? size / 2 : Mathf.Clamp(p, h, size - h);
        return new Vector2(Axis(at.X, half.X, mapSize.X), Axis(at.Y, half.Y, mapSize.Y));
    }

    private static void AddCones(SubViewport viewport, World world, bool light, Color? dim = null, bool glow = false)
    {
        var cones = new SpikeCones { Dim = dim, Glow = glow };
        cones.Bind(world, light);
        viewport.AddChild(cones);
    }

    private static void AddPeople(SubViewport viewport, World world, ActorsView actors, RoleReadout roles, SpikeSheets sheets, SpikeShot shot, bool player)
    {
        var people = new SpikePeople();
        people.Bind(world, actors, roles, sheets.Urban, sheets.Characters, player, shot.Roguelike);
        viewport.AddChild(people);
    }

    /// <summary>One picture: file name, frame size, camera zoom (1 = 2× art, 1.5 = 3×), dusk or daylight, which people.</summary>
    private sealed record SpikeShot(string File, int Width, int Height, float Zoom, bool Dusk, bool Roguelike);

    /// <summary>The four candidate sheets.</summary>
    private sealed record SpikeSheets(SpikeSheet City, SpikeSheet Indoor, SpikeSheet Characters, SpikeSheet Urban);
}
