using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Map;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>
/// Draws Projections (coloured by state, with their vision cones) and the player (with a facing indicator).
/// Cones are the exact visibility polygons from Core's <see cref="VisionConeBuilder"/>, built from the eye position and
/// facing the last perception pass used — what is shaded is exactly what that NPC can see. Bodies are interpolated
/// between ticks. All buffers are cached: drawing a frame allocates no managed memory. What the Projections think of the
/// player (suspicion, marks, pulses) is drawn on top by <see cref="AwarenessView"/>. Real staff wear their role's uniform and
/// so does the player while in a role (<see cref="RoleReadout"/>, drawn by <see cref="UniformPainter"/>).
/// </summary>
public partial class ActorsView : Node2D
{
    /// <summary>Share of a friendly cone's normal opacity left while its owner does not see the player.</summary>
    public const float IdleConeOpacity = 0.3f;

    private static readonly Vector2[] NoUvs = Array.Empty<Vector2>();

    private readonly Dictionary<string, Vec2> _previous = new();
    private readonly Dictionary<string, ConeCache> _cones = new();
    private readonly Vector2[] _triangle = new Vector2[3];
    private readonly Color[] _triangleColors = new Color[3];
    private readonly UniformPainter _uniforms = new();
    private World? _world;
    private RoleReadout? _roles;
    private VisionConeBuilder? _builder;

    /// <summary>Number of times this view has drawn (lets tests prove drawing actually ran headless).</summary>
    public long DrawCount { get; private set; }

    /// <summary>0..1 between the previous and the current tick.</summary>
    public float Alpha { get; set; } = 1f;

    public void Bind(World world, RoleReadout roles)
    {
        _world = world;
        _roles = roles;
        _builder = new VisionConeBuilder(world.Map, world.Context.Sight);
        foreach (var npc in world.State.Npcs) _cones[npc.Id] = new ConeCache();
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
        DrawCount++;
        var npcs = _world.State.Npcs;
        for (var i = 0; i < npcs.Count; i++) DrawCone(npcs[i], npcs[i].EyeRange, npcs[i].EyeHalfAngle);
        for (var i = 0; i < npcs.Count; i++) DrawNpc(npcs[i], i);
        DrawPlayer();
    }

    private void DrawNpc(NpcState npc, int index)
    {
        var pos = PixelPosition(npc.Id, npc.Position);
        var color = _world!.Context.Lookup.Npcs[npc.Id].Contact ? new Color(0.6f, 0.6f, 0.65f) : Palette.Mood(npc.Mood);
        DrawCircle(pos, 10, color);
        DrawArc(pos, 10, 0, Mathf.Tau, 20, new Color(0, 0, 0, 0.6f), 1.5f);
        var f = new Vector2(npc.Facing.X, npc.Facing.Y).Normalized();
        DrawLine(pos, pos + (f * 12), new Color(0, 0, 0, 0.7f), 2);
        if (_roles!.StaffRoleOf(index) is { } staff) _uniforms.Draw(this, staff.Id, pos, f, 10f);
    }

    private void DrawCone(NpcState npc, float range, float halfAngle)
    {
        // A deeper layer brings Projections this view has not drawn yet (allocates once per new Projection, on a layer change).
        if (!_cones.TryGetValue(npc.Id, out var cache)) _cones[npc.Id] = cache = new ConeCache();
        if (cache.Tick != _world!.State.Tick)
        {
            _builder!.Build(npc.EyePosition, npc.EyeFacing, range, halfAngle, cache.Rim);
            cache.SetPixels();
            cache.Eye = Palette.ToPixels(npc.EyePosition);
            cache.Tick = _world.State.Tick;
        }

        if (cache.Count < 2) return;
        // A friendly Projection that does not see the player is background: its cone fades so the ones that matter stand out.
        var opacity = npc.Mood != NpcMood.Friendly ? 0.14f : npc.SeesPlayer ? 0.07f : 0.07f * IdleConeOpacity;
        var color = new Color(Palette.Mood(npc.Mood), opacity);
        _triangleColors[0] = _triangleColors[1] = _triangleColors[2] = color;
        _triangle[0] = cache.Eye;
        for (var i = 1; i < cache.Count; i++)
        {
            _triangle[1] = cache.Pixels[i - 1];
            _triangle[2] = cache.Pixels[i];
            DrawPrimitive(_triangle, _triangleColors, NoUvs);
        }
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
        if (_roles!.Role is { } role) _uniforms.Draw(this, role.Id, pos, f, 9 * scale, alpha);
        if (p.Inventory.Contains("briefcase"))
            DrawRect(new Rect2(pos + new Vector2(6, 2), new Vector2(9, 7)), new Color(0.35f, 0.2f, 0.1f, alpha));
    }

    /// <summary>Per-NPC cone, rebuilt once per simulation tick into reusable buffers.</summary>
    private sealed class ConeCache
    {
        public List<Vec2> Rim { get; } = new();
        public Vector2[] Pixels { get; private set; } = new Vector2[64];
        public int Count { get; private set; }
        public Vector2 Eye { get; set; }
        public long Tick { get; set; } = -1;

        public void SetPixels()
        {
            if (Pixels.Length < Rim.Count) Pixels = new Vector2[Math.Max(Rim.Count, Pixels.Length * 2)];
            for (var i = 0; i < Rim.Count; i++) Pixels[i] = Palette.ToPixels(Rim[i]);
            Count = Rim.Count;
        }
    }
}
