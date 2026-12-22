using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Map;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>
/// Owns the Projections' vision cones and draws the player's ground ring; the people themselves are its child
/// <see cref="PeopleView"/> (walker sprites, drawn above the ring). Cones are the exact visibility polygons from Core's
/// <see cref="VisionConeBuilder"/>, built from the eye position and facing the last perception pass used — what is lit is
/// exactly what that NPC can see. They are drawn as light into the dusk's mask (<see cref="DrawLights"/>), not here. Bodies are interpolated
/// between ticks. All buffers are cached: drawing a frame allocates no managed memory. What the Projections think of the
/// player (suspicion, marks, pulses) is drawn on top by <see cref="AwarenessView"/>. Real staff wear their role's uniform and
/// so does the player while in a role (<see cref="RoleReadout"/>, drawn by <see cref="UniformPainter"/> via the people view).
/// </summary>
public partial class ActorsView : Node2D
{
    /// <summary>Share of a friendly cone's normal opacity left while its owner does not see the player (the G0 spike's daylight cones).</summary>
    public const float IdleConeOpacity = 0.3f;

    private static readonly Vector2[] NoUvs = Array.Empty<Vector2>();

    private const float HopSeconds = 0.35f, HopHeight = 14f;
    private readonly Dictionary<string, Vec2> _previous = new();
    private readonly Dictionary<string, (Vec2 From, long Tick)> _hops = new();
    private readonly Dictionary<string, ConeCache> _cones = new();
    private readonly Vector2[] _triangle = new Vector2[3];
    private readonly Color[] _triangleColors = new Color[3];
    private static readonly Color MarkerShade = new(0f, 0f, 0f, 0.6f);
    private static readonly Color RimLight = new(0.85f, 0.85f, 0.85f, 1f);
    private int[] _lightOrder = Array.Empty<int>();
    private float[] _lightKeys = Array.Empty<float>();

    private World? _world;
    private RoleReadout? _roles;
    private VisionConeBuilder? _builder;

    /// <summary>Number of times this view has drawn (lets tests prove drawing actually ran headless).</summary>
    public long DrawCount { get; private set; }

    /// <summary>Number of times the cones were drawn into the dusk's light mask (proves the mask runs headless too).</summary>
    public long LightDrawCount { get; private set; }

    /// <summary>0..1 between the previous and the current tick.</summary>
    public float Alpha { get; set; } = 1f;

    /// <summary>Where the train is drawn; whoever rides it is drawn with it. Null when bound without one (the G0 spike).</summary>
    public TrainPose? Train { get; private set; }

    /// <summary>The walkers; null when bound without art (the G0 spike draws its own people).</summary>
    public PeopleView? People { get; private set; }

    public void Bind(World world, RoleReadout roles, SpriteCatalog? art = null, TrainPose? train = null)
    {
        Train = train;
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

    /// <summary>Someone was set down on the platform: they hop there from <paramref name="from"/>, so the eye can follow.</summary>
    public void Hop(string id, Vec2 from) => _hops[id] = (from, _world!.State.Tick);

    /// <summary>Forgets hops under way (another town).</summary>
    public void ClearHops() => _hops.Clear();

    /// <summary>Interpolated pixel position of an actor.</summary>
    public Vector2 PixelPosition(string id, Vec2 current)
    {
        if (_hops.TryGetValue(id, out var hop))
        {
            var p01 = (_world!.State.Tick - hop.Tick + Alpha - 1f) * _world.TickSeconds / HopSeconds;
            if (p01 < 1f)
            {
                p01 = Math.Max(0f, p01);
                return Palette.ToPixels(Vec2.Lerp(hop.From, current, p01)) - new Vector2(0, MathF.Sin(p01 * MathF.PI) * HopHeight);
            }

            _hops.Remove(id);
        }

        var prev = _previous.TryGetValue(id, out var p) ? p : current;
        // Teleports (respawn, hiding) should not smear across the map.
        if (Vec2.Distance(prev, current) > 2f) prev = current;
        var at = Palette.ToPixels(Vec2.Lerp(prev, current, Alpha));
        return Train?.Carry(at) ?? at;
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (_world is null) return;
        DrawCount++;
        if (_world.State.Player.Hidden) return;
        // The player's ground ring: drawn under the walker, above the dusk, so the eye finds them in a crowd.
        var at = PixelPosition("player", _world.State.Player.Position) + new Vector2(0, 11f);
        if (Train?.Swallows(at) == true) return;
        DrawSetTransform(at, 0f, new Vector2(1f, 0.45f));
        DrawArc(Vector2.Zero, 13f, 0, Mathf.Tau, 28, MarkerShade, 6f);
        DrawArc(Vector2.Zero, 13f, 0, Mathf.Tau, 28, Palette.PlayerMarker, 3f);
        DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    /// <summary>
    /// Draws every cone as light into the dusk's light mask (<see cref="DuskLayer"/>): opaque, dimmest first, so where cones
    /// overlap the brighter one wins (a max, never a sum). Brightest at the eye, a little dimmer at the rim.
    /// </summary>
    public void DrawLights(Node2D canvas)
    {
        if (_world is null) return;
        LightDrawCount++;
        var npcs = _world.State.Npcs;
        if (_lightOrder.Length != npcs.Count)
        {
            _lightOrder = new int[npcs.Count]; // only when the cast changes (a new layer)
            _lightKeys = new float[npcs.Count];
        }

        for (var i = 0; i < npcs.Count; i++)
        {
            _lightOrder[i] = i;
            var c = Palette.ConeLight(npcs[i].Mood, npcs[i].SeesPlayer);
            _lightKeys[i] = c.R + c.G + c.B;
        }

        Array.Sort(_lightKeys, _lightOrder, 0, npcs.Count);
        for (var k = 0; k < npcs.Count; k++) DrawCone(canvas, npcs[_lightOrder[k]]);
    }

    private void DrawCone(Node2D canvas, NpcState npc)
    {
        // A deeper layer brings Projections this view has not drawn yet (allocates once per new Projection, on a layer change).
        if (!_cones.TryGetValue(npc.Id, out var cache)) _cones[npc.Id] = cache = new ConeCache();
        if (cache.Tick != _world!.State.Tick)
        {
            _builder!.Build(npc.EyePosition, npc.EyeFacing, npc.EyeRange, npc.EyeHalfAngle, cache.Rim);
            cache.SetPixels();
            cache.Eye = Palette.ToPixels(npc.EyePosition);
            cache.Tick = _world.State.Tick;
        }

        if (cache.Count < 2) return;
        var light = Palette.ConeLight(npc.Mood, npc.SeesPlayer);
        _triangleColors[0] = light;
        _triangleColors[1] = _triangleColors[2] = light * RimLight;
        _triangle[0] = cache.Eye;
        for (var i = 1; i < cache.Count; i++)
        {
            _triangle[1] = cache.Pixels[i - 1];
            _triangle[2] = cache.Pixels[i];
            canvas.DrawPrimitive(_triangle, _triangleColors, NoUvs);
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
