using Godot;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// Follows the player smoothly and sways with Dream Tension. The map is shown at an integer art scale chosen by the
/// window height, <c>floor(height / 360)</c> (2× at 720p, 3× at 1080p), so pixels stay square and the view distance is
/// the same at every size; holding Tab shows the whole map. An axis the view covers whole is centred, never pinned.
/// </summary>
public partial class CameraRig : Camera2D
{
    private World? _world;
    private ActorsView? _actors;
    private double _time;
    private readonly StringName _overviewAction = InputSetup.Overview; // cached: a string argument allocates a StringName per call
    private bool _overview;

    public void Bind(World world, ActorsView actors)
    {
        _world = world;
        _actors = actors;
        PositionSmoothingEnabled = true;
        PositionSmoothingSpeed = 6f;
        LimitEnabled = false;
        Zoom = Vector2.One * PlayZoom(GetWindow().Size.Y, GetViewportRect().Size.Y);
        GlobalPosition = Centre(Palette.ToPixels(world.State.Player.Position), MapSize(world), GetViewportRect().Size / Zoom);
        ResetSmoothing();
    }

    /// <summary>
    /// Camera zoom that shows the 16 px art at <c>max(1, floor(windowHeight / 360))</c> screen pixels per art pixel,
    /// undoing the window's own canvas stretch (<paramref name="canvasHeight"/> = the viewport's visible height).
    /// </summary>
    public static float PlayZoom(int windowHeight, float canvasHeight)
    {
        if (windowHeight <= 0 || canvasHeight <= 0) return 1f; // no real window (headless)
        var artScale = Math.Max(1, windowHeight / 360);
        var stretch = windowHeight / canvasHeight;
        return artScale * 0.5f / stretch; // one art pixel is two world pixels (16 px art on 32 px tiles)
    }

    /// <summary>The camera centre that keeps <paramref name="view"/> inside the map; an axis it covers whole is centred.</summary>
    public static Vector2 Centre(Vector2 target, Vector2 map, Vector2 view)
    {
        static float Axis(float p, float half, float size) => size <= half * 2 ? size / 2 : Mathf.Clamp(p, half, size - half);
        return new Vector2(Axis(target.X, view.X / 2, map.X), Axis(target.Y, view.Y / 2, map.Y));
    }

    private static Vector2 MapSize(World world) => new Vector2(world.Map.Width, world.Map.Height) * Palette.Tile;

    public override void _Process(double delta)
    {
        if (_world is null || _actors is null) return;
        _time += delta;
        var map = MapSize(_world);
        var canvas = GetViewportRect().Size;
        var overview = Input.IsActionPressed(_overviewAction);
        var zoom = overview ? Math.Min(canvas.X / map.X, canvas.Y / map.Y) : PlayZoom(GetWindow().Size.Y, canvas.Y);
        Zoom = Vector2.One * zoom;
        GlobalPosition = Centre(_actors.PixelPosition("player", _world.State.Player.Position), map, canvas / zoom);
        if (overview != _overview) ResetSmoothing(); // jump between the two views, no slide across the map
        _overview = overview;
        var tension = overview ? 0f : _world.State.Dream.Tension / 100f;
        Offset = new Vector2((float)Math.Sin(_time * 1.3) * 6f, (float)Math.Cos(_time * 0.9) * 4f) * tension;
        Rotation = (float)Math.Sin(_time * 0.7) * 0.02f * tension;
    }
}
