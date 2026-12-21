using Godot;
using Wdid.Core.Simulation;

namespace Wdid.Presentation;

/// <summary>
/// The screen-edge half of "you are being watched": a soft glow along all four edges while a Projection that is Uneasy
/// or worse sees the player — tinted by the worst mood among the watchers, stronger with more of them — and a flash in the
/// witness colour for about a second when a strange act is noticed. Friendly watchers leave the edge dark (playtest: in
/// the café it never went out); they show only as the ring around the player. It exists because that ring is easy to miss
/// while looking elsewhere; the edge of the screen is always in view. Four gradient quads from cached buffers: no
/// allocation per frame. Since G4 the colours are mixed with the layer's dusk tone and the band is thinner and softer.
/// </summary>
public partial class WatchedVignette : CanvasLayer
{
    /// <summary>How long the edge flashes after a noticed act (simulated seconds).</summary>
    public const float FlashSeconds = 1f;

    private const float EdgePixels = 36f;

    /// <summary>Share of the layer's own tone mixed into the edge colour, so it sits in the dusk instead of on top of it.</summary>
    private const float ToneMix = 0.45f;
    private static readonly Vector2[] NoUvs = Array.Empty<Vector2>();
    private readonly Vector2[] _quad = new Vector2[4];
    private readonly Color[] _colors = new Color[4];
    private World? _world;
    private ActorsView? _actors;
    private NoticeReadout? _notice;
    private DrawCanvas _canvas = null!;

    /// <summary>Edge opacity drawn in the last frame (0 = nothing; read by the smoke test).</summary>
    public float LastStrength { get; private set; }

    /// <summary>Strongest edge opacity drawn so far.</summary>
    public float PeakStrength { get; private set; }

    public void Bind(World world, ActorsView actors, NoticeReadout notice)
    {
        _world = world;
        _actors = actors;
        _notice = notice;
        Layer = 1; // above the world and its distortion, below the HUD
        _canvas = new DrawCanvas { MouseFilter = Control.MouseFilterEnum.Ignore, OnDraw = Draw };
        _canvas.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_canvas);
    }

    public override void _Process(double delta) => _canvas.QueueRedraw();

    private void Draw(Control canvas)
    {
        if (_world is null) return;
        var notice = _notice!;
        var size = canvas.Size;
        LastStrength = 0f;
        if (notice.Watchers > 0 && NoticeReadout.Severity(notice.WorstWatcherMood) >= NoticeReadout.Severity(Wdid.Core.State.NpcMood.Uneasy))
        {
            var strength = MathF.Min(0.45f, 0.14f + (0.035f * NoticeReadout.Severity(notice.WorstWatcherMood)) + (0.02f * Math.Min(notice.Watchers, 6)));
            DrawEdges(canvas, size, EdgePixels, new Color(Toned(Palette.Watch(notice.WorstWatcherMood)), strength));
            LastStrength = strength;
        }

        var pulse = AwarenessView.Phase(_world, notice.PulseTick, _actors!.Alpha, FlashSeconds);
        if (pulse < 1f)
        {
            var flash = (notice.PulseShocked ? 0.4f : 0.5f) * (1f - pulse);
            var color = Toned(notice.PulseShocked ? Palette.Alarm : Palette.Witnesses(notice.PulseWitnesses));
            DrawEdges(canvas, size, EdgePixels * (notice.PulseShocked ? 1.7f : 1.3f), new Color(color, flash));
            LastStrength = MathF.Max(LastStrength, flash);
        }

        PeakStrength = MathF.Max(PeakStrength, LastStrength);
    }

    /// <summary>A signal colour mixed with the layer's dusk tone (brightened), e.g. no yellow-green over layer 2's blue.</summary>
    private Color Toned(Color signal)
    {
        var tone = Palette.Dusk(_world!.State.Layer.Number).Ambient;
        var top = MathF.Max(tone.R, MathF.Max(tone.G, tone.B));
        return signal.Lerp(new Color(tone.R / top, tone.G / top, tone.B / top), ToneMix);
    }

    private void DrawEdges(Control canvas, Vector2 size, float depth, Color color)
    {
        var clear = new Color(color, 0f);
        Edge(canvas, new Vector2(0, 0), new Vector2(size.X, 0), new Vector2(size.X, depth), new Vector2(0, depth), color, clear);
        Edge(canvas, new Vector2(0, size.Y), new Vector2(size.X, size.Y), new Vector2(size.X, size.Y - depth), new Vector2(0, size.Y - depth), color, clear);
        Edge(canvas, new Vector2(0, 0), new Vector2(0, size.Y), new Vector2(depth, size.Y), new Vector2(depth, 0), color, clear);
        Edge(canvas, new Vector2(size.X, 0), new Vector2(size.X, size.Y), new Vector2(size.X - depth, size.Y), new Vector2(size.X - depth, 0), color, clear);
    }

    /// <summary>One quad: the first two corners lie on the screen edge (full colour), the other two inside (transparent).</summary>
    private void Edge(Control canvas, Vector2 outerA, Vector2 outerB, Vector2 innerB, Vector2 innerA, Color outer, Color inner)
    {
        _quad[0] = outerA;
        _quad[1] = outerB;
        _quad[2] = innerB;
        _quad[3] = innerA;
        _colors[0] = _colors[1] = outer;
        _colors[2] = _colors[3] = inner;
        canvas.DrawPrimitive(_quad, _colors, NoUvs);
    }
}
