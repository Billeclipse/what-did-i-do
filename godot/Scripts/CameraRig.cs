using Godot;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>Follows the player smoothly and sways with Dream Tension.</summary>
public partial class CameraRig : Camera2D
{
    private World? _world;
    private ActorsView? _actors;
    private double _time;

    public void Bind(World world, ActorsView actors)
    {
        _world = world;
        _actors = actors;
        PositionSmoothingEnabled = true;
        PositionSmoothingSpeed = 6f;
        LimitLeft = 0;
        LimitTop = 0;
        LimitRight = (int)(world.Map.Width * Palette.Tile);
        LimitBottom = (int)(world.Map.Height * Palette.Tile);
        GlobalPosition = Palette.ToPixels(world.State.Player.Position);
    }

    public override void _Process(double delta)
    {
        if (_world is null || _actors is null) return;
        _time += delta;
        GlobalPosition = _actors.PixelPosition("player", _world.State.Player.Position);
        var tension = _world.State.Dream.Tension / 100f;
        Offset = new Vector2((float)Math.Sin(_time * 1.3) * 6f, (float)Math.Cos(_time * 0.9) * 4f) * tension;
        Rotation = (float)Math.Sin(_time * 0.7) * 0.02f * tension;
    }
}
