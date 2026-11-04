using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>
/// Draws Projections (coloured by state, with faint occlusion-aware vision cones) and the player (with a facing
/// indicator). Positions are interpolated between the last two simulation ticks for smooth motion.
/// </summary>
public partial class ActorsView : Node2D
{
    private const int ConeRays = 18;
    private readonly Dictionary<string, Vec2> _previous = new();
    private World? _world;

    /// <summary>0..1 between the previous and the current tick.</summary>
    public float Alpha { get; set; } = 1f;

    public void Bind(World world)
    {
        _world = world;
        CapturePrevious();
    }

    /// <summary>Remembers positions before a tick (for interpolation).</summary>
    public void CapturePrevious()
    {
        if (_world is null) return;
        _previous["player"] = _world.State.Player.Position;
        foreach (var npc in _world.State.Npcs) _previous[npc.Id] = npc.Position;
    }

    /// <summary>Interpolated pixel position of an actor.</summary>
    public Vector2 PixelPosition(string id, Vec2 current)
    {
        var prev = _previous.TryGetValue(id, out var p) ? p : current;
        // Teleports (respawn, hiding) should not smear across the map.
        if (Vec2.Distance(prev, current) > 2f) prev = current;
        return Palette.ToPixels(Vec2.Lerp(prev, current, Alpha));
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (_world is null) return;
        var font = ThemeDB.FallbackFont;
        var perception = _world.Config.Balance.Perception;
        foreach (var npc in _world.State.Npcs)
        {
            var pos = PixelPosition(npc.Id, npc.Position);
            var color = Palette.Mood(npc.Mood);
            DrawCone(npc, pos, perception.VisionRange, perception.VisionHalfAngleDegrees, color);
        }

        foreach (var npc in _world.State.Npcs)
        {
            var pos = PixelPosition(npc.Id, npc.Position);
            var color = _world.Context.Lookup.Npcs[npc.Id].Contact ? new Color(0.6f, 0.6f, 0.65f) : Palette.Mood(npc.Mood);
            DrawCircle(pos, 10, color);
            DrawArc(pos, 10, 0, Mathf.Tau, 20, new Color(0, 0, 0, 0.6f), 1.5f);
            var f = new Vector2(npc.Facing.X, npc.Facing.Y).Normalized();
            DrawLine(pos, pos + (f * 12), new Color(0, 0, 0, 0.7f), 2);
            if (npc.Mood is NpcMood.Uneasy or NpcMood.Suspicious or NpcMood.Hostile or NpcMood.Searching)
            {
                var mark = npc.Mood switch { NpcMood.Uneasy => "?", NpcMood.Searching => "??", _ => "!" };
                DrawString(font, pos + new Vector2(-4, -14), mark, HorizontalAlignment.Left, -1, 14, color);
            }
        }

        DrawPlayer();
    }

    private void DrawCone(NpcState npc, Vector2 pos, float range, float halfAngleDeg, Color color)
    {
        var facing = new Vector2(npc.Facing.X, npc.Facing.Y);
        if (facing.LengthSquared() < 1e-6f) return;
        var baseAngle = facing.Angle();
        var half = Mathf.DegToRad(halfAngleDeg);
        var points = new Vector2[ConeRays + 2];
        points[0] = pos;
        var origin = npc.Position;
        for (var i = 0; i <= ConeRays; i++)
        {
            var a = baseAngle - half + (2 * half * i / ConeRays);
            var dir = new Vec2(MathF.Cos(a), MathF.Sin(a));
            var length = RayLength(origin, dir, range);
            points[i + 1] = pos + (new Vector2(dir.X, dir.Y) * length * Palette.Tile);
        }

        var alpha = npc.Mood == NpcMood.Friendly ? 0.07f : 0.14f;
        DrawColoredPolygon(points, new Color(color, alpha));
    }

    /// <summary>Visual-only ray march against opaque tiles.</summary>
    private float RayLength(Vec2 origin, Vec2 dir, float range)
    {
        const float step = 0.25f;
        for (var d = step; d <= range; d += step)
            if (_world!.Map.IsOpaque(GridPos.FromWorld(origin + (dir * d)))) return d;
        return range;
    }

    private void DrawPlayer()
    {
        var p = _world!.State.Player;
        var pos = PixelPosition("player", p.Position);
        var scale = p.IsJumping ? 1.35f : p.Elevated ? 1.15f : 1f;
        var alpha = p.Hidden ? 0.35f : 1f;
        if (p.IsJumping || p.Elevated) DrawCircle(pos + new Vector2(3, 5), 9, new Color(0, 0, 0, 0.3f));
        DrawCircle(pos, 9 * scale, new Color(Palette.Player, alpha));
        DrawArc(pos, 9 * scale, 0, Mathf.Tau, 24, new Color(0.1f, 0.1f, 0.3f, alpha), 2);
        var f = new Vector2(p.Facing.X, p.Facing.Y).Normalized();
        DrawLine(pos, pos + (f * 16 * scale), new Color(0.2f, 0.3f, 0.9f, alpha), 3);
        if (p.Inventory.Contains("briefcase"))
            DrawRect(new Rect2(pos + new Vector2(6, 2), new Vector2(9, 7)), new Color(0.35f, 0.2f, 0.1f, alpha));
    }
}
