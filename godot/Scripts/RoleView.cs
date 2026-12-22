using Godot;
using Wdid.Core.Config;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>
/// Makes a worn role readable on the map, drawn over the actors from Core only (<see cref="RoleReadout"/> and the world
/// state): a faint uniform where one can be put on; the change of clothes as a ring filling over its 1.5 s at the uniform
/// spot; above whoever asks for service a bell inside a countdown ring that empties with the duty time, ringing (a pulse,
/// audio comes later) when the request is raised and again every <see cref="BellEvery"/> s, turning red as time runs out
/// and green while being served; a tick or a cross when the request ends; and an eye above every Projection that saw the
/// change and knows the disguise. Allocates nothing per frame.
/// </summary>
public partial class RoleView : Node2D
{
    /// <summary>Seconds between two rings of the bell while a request is open.</summary>
    public const float BellEvery = 1.6f;

    /// <summary>Share of the duty time left below which the request turns urgent (red).</summary>
    public const float Urgent = 0.35f;

    private const float CloseSeconds = 0.9f;
    private const float RingRadius = 12f;
    private static readonly Color Back = new(0, 0, 0, 0.6f);
    private static readonly Color Bell = new(1f, 0.82f, 0.3f);
    private static readonly Color Late = new(1f, 0.25f, 0.2f);
    private static readonly Color Served = new(0.4f, 0.95f, 0.5f);
    private static readonly Color EyeWhite = new(0.95f, 0.92f, 1f);
    private static readonly Color Iris = new(0.62f, 0.35f, 0.95f);

    private readonly UniformPainter _uniforms = new();
    private readonly List<(Vector2 Pixels, string RoleId)> _spots = new();
    private World? _world;
    private ActorsView? _actors;
    private RoleReadout? _roles;
    private GameConfig? _spotsFor;
    private long _pointedOut = -1;

    /// <summary>Number of times this view has drawn (lets tests prove drawing actually ran headless).</summary>
    public long DrawCount { get; private set; }

    /// <summary>Frames that showed a role element beyond the uniform spots — a worn role, a change, a request, an eye — so the
    /// soak test can prove it measured them.</summary>
    public long RoleFrames { get; private set; }

    /// <summary>A refused change of clothes: the uniforms pulse for a moment, so the answer shows where one can be put on.</summary>
    public void PointOutUniforms() => _pointedOut = _world!.State.Tick;

    public void Bind(World world, ActorsView actors, RoleReadout roles)
    {
        _world = world;
        _actors = actors;
        _roles = roles;
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (_world is null) return;
        DrawCount++;
        if (!ReferenceEquals(_spotsFor, _world.Config)) CollectSpots(); // a new layer moves the uniforms (allocates then only)
        var roles = _roles!;
        var shown = roles.Role is not null; // the worn uniform and the HUD badge are on screen
        var pointed = AwarenessView.Phase(_world, _pointedOut, _actors!.Alpha, 2f * CloseSeconds);
        for (var i = 0; i < _spots.Count; i++)
        {
            if (pointed < 1f) DrawArc(_spots[i].Pixels, 14f + (30f * (pointed * 2f % 1f)), 0, Mathf.Tau, 32, new Color(UniformPainter.Accent(_spots[i].RoleId), 1f - (pointed * 2f % 1f)), 4f);
            if (roles.Changing && Palette.ToPixels(roles.ChangeSpot) == _spots[i].Pixels) continue;
            DrawSpot(_spots[i].Pixels, _spots[i].RoleId);
        }

        var npcs = _world.State.Npcs;
        for (var i = 0; i < npcs.Count; i++)
        {
            if (!npcs[i].KnowsDisguise) continue;
            DrawEye(_actors!.PixelPosition(npcs[i].Id, npcs[i].Position) + new Vector2(30f, -30f));
            shown = true;
        }

        if (roles.Changing)
        {
            DrawChange(Palette.ToPixels(roles.ChangeSpot), roles);
            shown = true;
        }

        var changed = AwarenessView.Phase(_world, roles.ChangedTick, _actors!.Alpha, CloseSeconds);
        if (changed < 1f && roles.Role is { } worn)
        {
            var at = _actors.PixelPosition(ActorIds.Player, _world.State.Player.Position);
            DrawArc(at, 12f + (30f * changed), 0, Mathf.Tau, 32, new Color(UniformPainter.Accent(worn.Id), 1f - changed), 3f);
            shown = true;
        }

        if (roles.RequesterIndex >= 0 && roles.RequesterIndex < npcs.Count)
        {
            var npc = npcs[roles.RequesterIndex];
            DrawDuty(Head(npc), roles);
            shown = true;
        }

        var closed = AwarenessView.Phase(_world, roles.ClosedTick, _actors.Alpha, CloseSeconds);
        if (closed < 1f && roles.ClosedIndex >= 0 && roles.ClosedIndex < npcs.Count)
        {
            DrawClosed(Head(npcs[roles.ClosedIndex]) + new Vector2(0, -10f * closed), roles.ClosedServed, closed);
            shown = true;
        }

        if (shown) RoleFrames++;
    }

    /// <summary>Where a request marker sits: above the head, higher when a "?" or "!" already sits there.</summary>
    private Vector2 Head(NpcState npc)
    {
        var lift = npc.Mood is NpcMood.Suspicious or NpcMood.Hostile ? 76f : 50f;
        return _actors!.PixelPosition(npc.Id, npc.Position) + new Vector2(0, -lift);
    }

    private void CollectSpots()
    {
        _spotsFor = _world!.Config;
        _spots.Clear();
        if (_spotsFor.Roles is not { } roles) return;
        var spots = _spotsFor.Level.HidingSpots;
        foreach (var role in roles.Roles)
        foreach (var id in role.UniformSpots)
        {
            for (var s = 0; s < spots.Count; s++)
                if (spots[s].Id == id) _spots.Add((Palette.ToPixels(new GridPos(spots[s].X, spots[s].Y).Center), role.Id));
        }
    }

    /// <summary>A uniform waiting at its spot: small and faint, so it is found by looking, not shouted.</summary>
    private void DrawSpot(Vector2 at, string roleId)
    {
        var c = at + new Vector2(10f, -10f);
        DrawCircle(c, 7f, new Color(0, 0, 0, 0.45f));
        _uniforms.Draw(this, roleId, c, Vector2.Up, 6f, 0.7f);
    }

    /// <summary>The change of clothes: a ring filling at the spot around the uniform going on (or the one coming off, struck through).</summary>
    private void DrawChange(Vector2 at, RoleReadout roles)
    {
        var target = roles.ChangingTo ?? roles.Role;
        var color = target is null ? Colors.White : UniformPainter.Accent(target.Id);
        DrawCircle(at, 20f, Back);
        DrawArc(at, 20f, 0, Mathf.Tau, 36, new Color(1, 1, 1, 0.25f), 4f);
        var end = -Mathf.Pi / 2 + (Mathf.Tau * roles.ChangeProgress);
        if (roles.ChangeProgress > 0.001f) DrawArc(at, 20f, -Mathf.Pi / 2, end, 36, color, 4f);
        if (target is null) return;
        _uniforms.Draw(this, target.Id, at, Vector2.Up, 11f, roles.ChangingTo is null ? 0.5f : 1f);
        if (roles.ChangingTo is null) DrawLine(at + new Vector2(-9, 9), at + new Vector2(9, -9), Late, 2.5f);
    }

    /// <summary>The open request: a bell in a ring that empties as the duty time runs out; the bell rings in pulses.</summary>
    private void DrawDuty(Vector2 at, RoleReadout roles)
    {
        var serving = roles.ServeProgress > 0f;
        var color = serving ? Served : roles.DutyLeft < Urgent ? Late : Bell;
        var age = roles.DutyAge + (_actors!.Alpha * _world!.TickSeconds);

        // The ring: from the first moment of each period it expands and fades (the bell "sound" for now).
        var ring = age % BellEvery / 0.7f;
        if (ring < 1f) DrawArc(at, RingRadius + (18f * ring), 0, Mathf.Tau, 28, new Color(color, 0.8f * (1f - ring)), 1f + (3f * (1f - ring)));

        DrawCircle(at, RingRadius + 2f, Back);
        DrawArc(at, RingRadius, 0, Mathf.Tau, 28, new Color(1, 1, 1, 0.18f), 3.5f);
        var fill = serving ? roles.ServeProgress : roles.DutyLeft;
        if (fill > 0.001f) DrawArc(at, RingRadius, -Mathf.Pi / 2, -Mathf.Pi / 2 + (Mathf.Tau * fill), 28, color, 3.5f);

        // The bell itself swings while it rings, harder the later it gets.
        var swing = ring < 1f ? MathF.Sin(age * 28f) * (1f - ring) * (roles.DutyLeft < Urgent ? 2.5f : 1.5f) : 0f;
        var b = at + new Vector2(swing, 0);
        DrawCircle(b + new Vector2(0, -1.5f), 4.5f, color);
        DrawRect(new Rect2(b + new Vector2(-4.5f, -1.5f), new Vector2(9f, 4f)), color);
        DrawLine(b + new Vector2(-6.5f, 2.8f), b + new Vector2(6.5f, 2.8f), color, 2f);
        DrawCircle(b + new Vector2(-swing * 0.6f, 5f), 1.6f, color);
        DrawLine(b + new Vector2(0, -6f), b + new Vector2(0, -8f), color, 1.5f);
    }

    /// <summary>How a request ended: a green tick (served) or a red cross (ignored), rising and fading.</summary>
    private void DrawClosed(Vector2 at, bool served, float phase)
    {
        var fade = 1f - phase;
        DrawCircle(at, 11f, new Color(0, 0, 0, 0.55f * fade));
        if (served)
        {
            var c = new Color(Served, fade);
            DrawLine(at + new Vector2(-5, 0), at + new Vector2(-1.5f, 4), c, 3f);
            DrawLine(at + new Vector2(-1.5f, 4), at + new Vector2(6, -5), c, 3f);
            return;
        }

        var x = new Color(Late, fade);
        DrawLine(at + new Vector2(-5, -5), at + new Vector2(5, 5), x, 3f);
        DrawLine(at + new Vector2(-5, 5), at + new Vector2(5, -5), x, 3f);
        DrawArc(at, 11f + (14f * phase), 0, Mathf.Tau, 24, x, 2f);
    }

    /// <summary>"I know what you are": an open eye on a dark disc.</summary>
    private void DrawEye(Vector2 at)
    {
        DrawCircle(at, 10f, new Color(0, 0, 0, 0.7f));
        DrawArc(at + new Vector2(0, 6f), 10f, -Mathf.Pi * 0.82f, -Mathf.Pi * 0.18f, 12, EyeWhite, 2f);
        DrawArc(at + new Vector2(0, -6f), 10f, Mathf.Pi * 0.18f, Mathf.Pi * 0.82f, 12, EyeWhite, 2f);
        DrawCircle(at, 3.6f, Iris);
        DrawCircle(at, 1.6f, Colors.Black);
    }
}
