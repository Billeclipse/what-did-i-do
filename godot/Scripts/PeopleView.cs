using Godot;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>
/// Draws the people as RPG Urban Pack walkers (design-art G2): four directions from the facing, walk frames only while
/// the Core position moved this tick (stepped by distance walked), the idle frame when still. 25+ Projections share six
/// bodies, so each gets hair and clothes from <c>people.gdshader</c>, chosen from its id (the same look every run). The
/// player is the one body never recoloured, drawn last with a white outline and a pink chevron above the head
/// (Projections get a soft pale outline, so nobody sinks into the dusk). Real staff wear a fixed work colour under
/// R3's code-drawn uniform; mood is never the body's colour (the awareness views show it). A child node draws the
/// uniforms and the carried briefcase on top, unaffected by the shader. Buffers are cached: a frame allocates nothing.
/// </summary>
public partial class PeopleView : Node2D
{
    public const string ShaderPath = "res://Shaders/people.gdshader";

    /// <summary>The player's walker: shown in its own colours only, so no Projection ever matches it.</summary>
    public const int PlayerBody = 0;

    private const float T = Palette.Tile;
    private const float StepPixels = 9f; // walked distance per walk frame (one art pixel is 2 world pixels)
    private const int Bodies = 6;
    private const int Mode = 0, Plain = 1, Silhouette = 2, CrowdSilhouette = 3;
    private const float CrowdOutlineAlpha = 0.5f;

    // Clothes 0-7 for the public (muted, none white or navy, so uniforms stay unique), then work and contact colours.
    private const int WaiterShirt = 8, ConductorJacket = 9, ContactCoat = 10, HunterCoat = 11;

    private static readonly Vector3[] HairColours =
    {
        Rgb(0.22f, 0.16f, 0.12f), Rgb(0.45f, 0.28f, 0.16f), Rgb(0.86f, 0.72f, 0.42f), Rgb(0.78f, 0.42f, 0.2f),
        Rgb(0.55f, 0.2f, 0.15f), Rgb(0.66f, 0.66f, 0.69f), Rgb(0.32f, 0.24f, 0.2f), Rgb(0.12f, 0.12f, 0.14f),
    };

    private static readonly Vector3[] ClothesColours =
    {
        Rgb(0.38f, 0.47f, 0.58f), Rgb(0.47f, 0.52f, 0.36f), Rgb(0.6f, 0.4f, 0.36f), Rgb(0.4f, 0.57f, 0.54f),
        Rgb(0.66f, 0.57f, 0.42f), Rgb(0.5f, 0.45f, 0.56f), Rgb(0.68f, 0.55f, 0.34f), Rgb(0.4f, 0.4f, 0.43f),
        Rgb(0.16f, 0.16f, 0.18f), Rgb(0.16f, 0.2f, 0.42f), Rgb(0.55f, 0.55f, 0.52f), Rgb(0.34f, 0.1f, 0.14f),
        Rgb(0.5f, 0.5f, 0.5f), Rgb(0.5f, 0.5f, 0.5f), Rgb(0.5f, 0.5f, 0.5f), Rgb(0.5f, 0.5f, 0.5f),
    };

    private static readonly Color Shadow = new(0, 0, 0, 0.3f);
    private static readonly Color Case = new(0.35f, 0.2f, 0.1f);
    private static readonly Color ChevronShade = new(0f, 0f, 0f, 0.75f);
    private readonly Vector2[] _chevron = new Vector2[3];

    private readonly UniformPainter _uniforms = new();
    private World? _world;
    private ActorsView? _actors;
    private RoleReadout? _roles;
    private SpriteSheet? _sheet;
    private readonly Dictionary<string, Look> _looks = new();
    private readonly Look _player = new();
    private readonly List<NpcState> _cast = new();
    private float[] _sortKeys = Array.Empty<float>();
    private int[] _order = Array.Empty<int>();
    private object? _looksFor;

    public void Bind(World world, ActorsView actors, RoleReadout roles, SpriteCatalog art)
    {
        _world = world;
        _actors = actors;
        _roles = roles;
        _sheet = art.Urban;
        var material = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath) ?? throw new InvalidOperationException($"{ShaderPath} does not load") };
        material.SetShaderParameter("hair", HairColours);
        material.SetShaderParameter("clothes", ClothesColours);
        Material = material;
        var dress = new DrawNode { OnDraw = DrawDress };
        AddChild(dress);
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (_world is null) return;
        Gather();
        var npcs = _cast;
        // Lower on screen = nearer: drawn later. Array.Sort on value arrays sorts in place without allocating.
        for (var i = 0; i < npcs.Count; i++)
        {
            _order[i] = i;
            _sortKeys[i] = npcs[i].Position.Y;
        }

        Array.Sort(_sortKeys, _order, 0, npcs.Count);
        for (var k = 0; k < npcs.Count; k++)
        {
            var i = _order[k];
            var npc = npcs[i];
            var look = _looks[npc.Id];
            var pos = Place(npc, i);
            if (_actors!.Train?.Swallows(pos) == true) continue;
            var body = BodyIn(look.Code);
            var frame = Frame(look, pos, i < _world.State.Npcs.Count && _actors.Moved(npc.Id, npc.Position));
            DrawOutline(body, pos, npc.Facing, frame, Code(body, 0, 0, CrowdSilhouette, CrowdOutlineAlpha));
            DrawWalker(body, pos, npc.Facing, frame, look.Code, 1f);
        }

        DrawPlayer();
    }

    private static int BodyIn(Color code) => (int)Math.Round(code.R * 255f) / 16;

    /// <summary>Encodes a look for the shader (see people.gdshader).</summary>
    public static Color Code(int body, int hair, int clothes, int mode, float alpha) =>
        new(((body * 16) + hair) / 255f, clothes / 255f, mode / 255f, alpha);

    private void DrawPlayer()
    {
        var p = _world!.State.Player;
        var pos = _actors!.PixelPosition(ActorIds.Player, p.Position);
        if (_actors.Train?.Swallows(pos) == true) return;
        var frame = Frame(_player, pos, _actors.Moved(ActorIds.Player, p.Position));
        var lift = p.IsJumping ? 8f : p.Elevated ? 4f : 0f;
        var alpha = p.Hidden ? 0.35f : 1f;
        if (lift > 0) DrawCircle(pos + new Vector2(0, 12), 9, Shadow);
        var at = pos - new Vector2(0, lift);
        if (!p.Hidden)
        {
            // Outline: the walker as a white silhouette one art pixel out in four directions, then the walker itself.
            DrawOutline(PlayerBody, at, p.Facing, frame, Code(PlayerBody, 0, 0, Silhouette, 0.95f));
        }

        DrawWalker(PlayerBody, at, p.Facing, frame, Code(PlayerBody, 0, 0, Plain, alpha), 1f);
    }

    /// <summary>The walker as a silhouette one art pixel out in four directions (drawn before the walker itself).</summary>
    private void DrawOutline(int body, Vector2 at, Vec2 facing, int frame, Color code)
    {
        DrawWalker(body, at + new Vector2(-2, 0), facing, frame, code, 1f);
        DrawWalker(body, at + new Vector2(2, 0), facing, frame, code, 1f);
        DrawWalker(body, at + new Vector2(0, -2), facing, frame, code, 1f);
        DrawWalker(body, at + new Vector2(0, 2), facing, frame, code, 1f);
    }

    /// <summary>Uniforms (player and real staff) and the carried briefcase, drawn above the bodies without the shader.</summary>
    private void DrawDress(Node2D canvas)
    {
        if (_world is null) return;
        for (var i = 0; i < _cast.Count; i++)
        {
            var npc = _cast[i];
            var look = _looks[npc.Id];
            if (look.Staff is null && !look.Hunts) continue;
            var at = Place(npc, i);
            if (_actors!.Train?.Swallows(at) == true) continue;
            if (look.Staff is { } staff) _uniforms.DrawWorn(canvas, staff, at, Facing(npc.Facing));
            if (look.Hunts) DrawLantern(canvas, at, npc.Facing);
        }

        var p = _world.State.Player;
        if (_actors!.Train?.Swallows(_actors.PixelPosition(ActorIds.Player, p.Position)) == true) return;
        var pos = _actors!.PixelPosition(ActorIds.Player, p.Position) - new Vector2(0, p.IsJumping ? 8f : p.Elevated ? 4f : 0f);
        var alpha = p.Hidden ? 0.35f : 1f;
        if (_roles!.Role is { } role) _uniforms.DrawWorn(canvas, role.Id, pos, Facing(p.Facing), alpha);
        if (!p.Hidden) DrawChevron(canvas, pos + new Vector2(0, -24f));
        if (p.Inventory.Contains("briefcase"))
        {
            var side = p.Facing.X > 0.3f ? 7f : -15f;
            canvas.DrawRect(new Rect2(pos + new Vector2(side, 3), new Vector2(8, 7)), new Color(Case, alpha));
            canvas.DrawRect(new Rect2(pos + new Vector2(side, 3), new Vector2(8, 7)), new Color(0, 0, 0, 0.7f * alpha), false, 1f);
        }
    }

    /// <summary>A hunter's lantern, held at the side in its own pool of light: whoever carries one looks into hiding places.</summary>
    private static void DrawLantern(Node2D canvas, Vector2 pos, Vec2 facing)
    {
        var at = pos + new Vector2(facing.X < 0 ? -14f : 14f, 5f); // at the side, so it never covers the face
        canvas.DrawCircle(at, 30f, new Color(Palette.Lantern, 0.12f));
        canvas.DrawCircle(at, 18f, new Color(Palette.Lantern, 0.2f));
        canvas.DrawArc(at - new Vector2(0, 5f), 4f, Mathf.Pi, Mathf.Tau, 8, Colors.Black, 2f);
        canvas.DrawRect(new Rect2(at - new Vector2(6f, 6f), new Vector2(12f, 13f)), Colors.Black);
        canvas.DrawRect(new Rect2(at - new Vector2(4f, 4f), new Vector2(8f, 9f)), Palette.Lantern);
    }

    /// <summary>The player's chevron above the head (pointing down at them), outlined so it reads on any floor or light.</summary>
    private void DrawChevron(Node2D canvas, Vector2 tip)
    {
        _chevron[0] = tip + new Vector2(-6f, -7f);
        _chevron[1] = tip;
        _chevron[2] = tip + new Vector2(6f, -7f);
        canvas.DrawPolyline(_chevron, ChevronShade, 6f);
        canvas.DrawPolyline(_chevron, Palette.PlayerMarker, 3f);
    }

    /// <summary>
    /// Draws walker <paramref name="body"/>: the sprite's body centre sits on the actor's position, where every S2/R3
    /// mark is anchored (arcs above the head at 28 px, rings round the body).
    /// </summary>
    private void DrawWalker(int body, Vector2 pos, Vec2 facing, int frame, Color code, float scale)
    {
        int column;
        if (Math.Abs(facing.Y) >= Math.Abs(facing.X)) column = facing.Y > 0 ? 24 : 25;
        else column = facing.X > 0 ? 26 : 23;
        var size = T * scale;
        var dest = new Rect2(pos - new Vector2(size / 2, size * 0.56f), new Vector2(size, size));
        _sheet!.Draw(this, (((3 * body) + frame) * SpriteCatalog.UrbanColumns) + column, dest, code);
    }

    /// <summary>0 = standing; 1 or 2 = walking, alternating every <see cref="StepPixels"/> walked.</summary>
    private static int Frame(Look who, Vector2 pos, bool moving)
    {
        who.Walked += pos.DistanceTo(who.Last) is var d && d < T ? d : 0f; // a teleport is not a walk
        who.Last = pos;
        return moving ? 1 + ((int)(who.Walked / StepPixels) % 2) : 0;
    }

    /// <summary>
    /// Everyone to draw this frame: the Projections in the world, then whoever is on the train while it rolls. Allocates
    /// only when somebody new is seen (a new layer).
    /// </summary>
    private void Gather()
    {
        if (!ReferenceEquals(_looksFor, _world!.Config))
        {
            _looksFor = _world.Config;
            _looks.Clear(); // the next layer composes its own staff and hunters
        }

        _cast.Clear();
        _cast.AddRange(_world.State.Npcs);
        if (_world.State.Riding is { } riding && _actors!.Train is { Visible: true }) _cast.AddRange(riding);
        for (var i = 0; i < _cast.Count; i++)
        {
            var npc = _cast[i];
            if (_looks.ContainsKey(npc.Id)) continue;
            var staff = StaffRole(npc.Id);
            _looks[npc.Id] = new Look { Code = LookOf(npc, staff), Staff = staff, Hunts = _world.Context.Lookup.Npcs[npc.Id].Hunts };
        }

        if (_order.Length >= _cast.Count) return;
        _sortKeys = new float[_cast.Count];
        _order = new int[_cast.Count];
    }

    /// <summary>Where the <paramref name="index"/>th of the cast is drawn; riders sit in the rolling train.</summary>
    private Vector2 Place(NpcState npc, int index) => index < _world!.State.Npcs.Count
        ? _actors!.PixelPosition(npc.Id, npc.Position)
        : Palette.ToPixels(npc.Position) + new Vector2(_actors!.Train!.Offset, 0);

    private string? StaffRole(string npcId)
    {
        foreach (var role in _world!.Config.Roles?.Roles ?? Array.Empty<Wdid.Core.Config.RoleConfig>())
            if (role.RealStaff.Contains(npcId)) return role.Id;
        return null;
    }

    /// <summary>Hair and clothes from the id (FNV-1a: string hashes differ per process), so a Projection looks the same every run.</summary>
    private Color LookOf(NpcState npc, string? staffRole)
    {
        var h = StableHash(npc.Id);
        var body = (int)(h % Bodies);
        var hair = (int)(h / Bodies % 8);
        var clothes = (int)(h / (Bodies * 8) % 8);
        if (_world!.Context.Lookup.Npcs[npc.Id].Contact) clothes = ContactCoat;
        else if (staffRole == UniformPainter.Waiter) clothes = WaiterShirt;
        else if (staffRole == UniformPainter.Conductor) clothes = ConductorJacket;
        else if (_world.Context.Lookup.Npcs[npc.Id].Hunts) clothes = HunterCoat;
        return Code(body, hair, clothes, Mode, 1f);
    }

    private static Vector2 Facing(Vec2 f) => new Vector2(f.X, f.Y).Normalized();

    private static Vector3 Rgb(float r, float g, float b) => new(r, g, b);

    private static uint StableHash(string s)
    {
        var h = 2166136261u;
        foreach (var ch in s) h = (h ^ ch) * 16777619u;
        return h;
    }

    /// <summary>How one person looks and how far they have walked (which picks the walk frame).</summary>
    private sealed class Look
    {
        public Color Code { get; init; }
        public string? Staff { get; init; }
        public bool Hunts { get; init; }
        public float Walked { get; set; }
        public Vector2 Last { get; set; }
    }
}
