using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Map;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>
/// Draws the Projections' vision cones and the player's soft glow; the people themselves are its child
/// <see cref="PeopleView"/> (walker sprites, drawn above the cones). Cones are the exact visibility polygons from Core's <see cref="VisionConeBuilder"/>, built from the eye position and
/// facing the last perception pass used — what is shaded is exactly what that NPC can see. Bodies are interpolated
/// between ticks. All buffers are cached: drawing a frame allocates no managed memory. What the Projections think of the
/// player (suspicion, marks, pulses) is drawn on top by <see cref="AwarenessView"/>. Real staff wear their role's uniform and
/// so does the player while in a role (<see cref="RoleReadout"/>, drawn by <see cref="UniformPainter"/> via the people view).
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
    private static readonly Color Glow = new(1f, 1f, 1f, 0.13f);

    private World? _world;
    private RoleReadout? _roles;
    private VisionConeBuilder? _builder;

    /// <summary>Number of times this view has drawn (lets tests prove drawing actually ran headless).</summary>
    public long DrawCount { get; private set; }

    /// <summary>0..1 between the previous and the current tick.</summary>
    public float Alpha { get; set; } = 1f;

    /// <summary>The walkers; null when bound without art (the G0 spike draws its own people).</summary>
    public PeopleView? People { get; private set; }

    public void Bind(World world, RoleReadout roles, SpriteCatalog? art = null)
    {
        _world = world;
        _roles = roles;
        _builder = new VisionConeBuilder(world.Map, world.Context.Sight);
        foreach (var npc in world.State.Npcs) _cones[npc.Id] = new ConeCache();
        CapturePrevious();
        if (art is null) return;
        People = new PeopleView();
        AddChild(People);
        People.Bind(world, this, roles, art);
    }

    /// <summary>True when the actor's Core position changed in the last tick (it is walking, not standing).</summary>
    public bool Moved(string id, Vec2 current) =>
        _previous.TryGetValue(id, out var p) && Vec2.Distance(p, current) is > 1e-4f and <= 2f;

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
        if (_world.State.Player.Hidden) return;
        // The player's soft glow: a pale disc under the walker, so the eye finds them in a crowd.
        var at = PixelPosition("player", _world.State.Player.Position);
        DrawCircle(at, 17f, Glow);
        DrawCircle(at, 12f, Glow);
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
