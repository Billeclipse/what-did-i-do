using Godot;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>
/// Makes being noticed readable without toasts, drawn over the actors from Core only (<see cref="NoticeReadout"/> and the
/// world state): a suspicion arc above every Projection's head (with a notch where it turns hostile), an Emotes Pack "?"
/// balloon when Suspicious and "!" when Hostile, the spot a searcher is heading for (its last known player position), a ring around the player
/// while anyone watches, and a short expanding pulse — on the player and on each witness — when a strange act is noticed,
/// coloured by how many saw it. A shocked witness gets a second, wider ring, and a line runs from it to everyone it alarms.
/// Allocates nothing per frame.
/// </summary>
public partial class AwarenessView : Node2D
{
    /// <summary>How long the notice pulse (and an alarm line) lasts, in simulated seconds.</summary>
    public const float PulseSeconds = 0.6f;

    /// <summary>The Emotes Pack balloons (style 1): "?" recoloured to the Suspicious orange, then "!" in its own red.</summary>
    public const string EmotesPath = "res://assets/emotes-pack/emotes.png";

    private static readonly Rect2 BalloonSuspicious = new(0, 0, 16, 16);
    private static readonly Rect2 BalloonHostile = new(16, 0, 16, 16);
    private const float ArcRadius = 28f;
    private const float ArcTrackWidth = 9f;
    private const float ArcFillWidth = 6f;
    private const float ArcStart = -Mathf.Pi * 5f / 6f; // 120° centred above the head
    private const float ArcSpan = Mathf.Pi * 2f / 3f;
    private static readonly Color ArcBack = new(0, 0, 0, 0.6f);
    private static readonly Color ArcTrack = new(0.9f, 0.92f, 1f, 0.22f); // the empty part stays visible on the dark map
    private static readonly Color Notch = new(1, 1, 1, 0.9f);
    private static readonly Color Outline = new(0, 0, 0, 0.85f);

    private World? _world;
    private ActorsView? _actors;
    private NoticeReadout? _notice;
    private Texture2D? _balloons;

    /// <summary>Number of times this view has drawn (lets tests prove drawing actually ran headless).</summary>
    public long DrawCount { get; private set; }

    public void Bind(World world, ActorsView actors, NoticeReadout notice)
    {
        _world = world;
        _actors = actors;
        _notice = notice;
        _balloons = GD.Load<Texture2D>(EmotesPath) ?? throw new InvalidOperationException($"{EmotesPath} does not load");
    }

    /// <summary>
    /// 0 at the moment something happened during <paramref name="sinceTick"/> → 1 once <paramref name="seconds"/> have
    /// passed (1 = nothing to show). Interpolated between ticks with <paramref name="alpha"/>.
    /// </summary>
    public static float Phase(World world, long sinceTick, float alpha, float seconds = PulseSeconds)
    {
        if (sinceTick < 0) return 1f;
        var age = (world.State.Tick - sinceTick - 1 + alpha) * world.TickSeconds;
        return Math.Clamp(age / seconds, 0f, 1f);
    }

    public override void _Process(double delta) => QueueRedraw();

    public override void _Draw()
    {
        if (_world is null) return;
        DrawCount++;
        var state = _world.State;
        var notice = _notice!;
        var actors = _actors!;
        var pulse = Phase(_world, notice.PulseTick, actors.Alpha);
        var alarm = Phase(_world, notice.AlarmTick, actors.Alpha);
        var pulseColor = Palette.Witnesses(notice.PulseWitnesses);
        var lookup = _world.Context.Lookup.Npcs;
        var npcs = state.Npcs;
        for (var i = 0; i < npcs.Count; i++)
        {
            var npc = npcs[i];
            if (lookup[npc.Id].Contact) continue;
            var pos = actors.PixelPosition(npc.Id, npc.Position);
            if (IsLookingFor(npc, out var lastKnown)) DrawLastKnown(pos, Palette.ToPixels(lastKnown), Palette.Mood(npc.Mood));
            if (alarm < 1f && notice.AlarmedBy(i) is var by and >= 0)
            {
                var from = actors.PixelPosition(npcs[by].Id, npcs[by].Position);
                DrawLine(from, pos, new Color(Palette.Alarm, 0.8f * (1f - alarm)), 2f);
                DrawPulse(pos, 11f, 10f, alarm, Palette.Alarm);
            }

            DrawSuspicion(npc, pos);
            if (pulse >= 1f || !notice.IsWitness(i)) continue;
            DrawPulse(pos, 11f, 16f, pulse, pulseColor);
            if (notice.IsShocked(i)) DrawPulse(pos, 11f, 34f, pulse, Palette.Alarm);
        }

        var player = actors.PixelPosition(ActorIds.Player, state.Player.Position);
        if (notice.Watchers > 0)
        {
            // Thicker with every pair of eyes; a slow throb (from the tick count) so it reads as "alive", not as decoration.
            var throb = 0.5f + (0.5f * MathF.Sin((state.Tick + actors.Alpha) * _world.TickSeconds * 4f));
            var width = 1.5f + (0.5f * Math.Min(notice.Watchers, 5));
            DrawArc(player, 14f + throb, 0, Mathf.Tau, 28, new Color(Palette.Watch(notice.WorstWatcherMood), 0.45f + (0.3f * throb)), width);
        }

        if (pulse >= 1f) return;
        DrawPulse(player, 12f, 64f, pulse, pulseColor);
        if (notice.PulseShocked) DrawPulse(player, 12f, 96f, pulse, Palette.Alarm);
    }

    private void DrawSuspicion(NpcState npc, Vector2 pos)
    {
        var color = Palette.Mood(npc.Mood);
        var fill = Math.Clamp(npc.Suspicion, 0f, 1f);
        if (fill > 0.005f)
        {
            // Nobody at 0 carries an arc: an empty track over every head hides the few that matter.
            DrawArc(pos, ArcRadius, ArcStart, ArcStart + ArcSpan, 20, ArcBack, ArcTrackWidth);
            DrawArc(pos, ArcRadius, ArcStart, ArcStart + ArcSpan, 20, ArcTrack, ArcFillWidth);
            DrawArc(pos, ArcRadius, ArcStart, ArcStart + (ArcSpan * fill), 20, color, ArcFillWidth);
            var hostileAt = ArcStart + (ArcSpan * _world!.Config.Balance.States.HostileEnter);
            var dir = new Vector2(MathF.Cos(hostileAt), MathF.Sin(hostileAt));
            DrawLine(pos + (dir * (ArcRadius - 6f)), pos + (dir * (ArcRadius + 6f)), Notch, 2f);
        }

        Rect2 balloon;
        if (npc.Mood == NpcMood.Suspicious) balloon = BalloonSuspicious;
        else if (npc.Mood == NpcMood.Hostile) balloon = BalloonHostile;
        else return;
        // 16 px art at 2x, its tail just above the arc.
        DrawTextureRectRegion(_balloons, new Rect2(pos + new Vector2(-16f, -ArcRadius - 34f), new Vector2(32f, 32f)), balloon);
    }

    /// <summary>
    /// True while a Projection is after a player it cannot see — searching, or hostile and out of sight — and has not yet
    /// reached the spot it last knew (standing on it, the marker would say nothing).
    /// </summary>
    public static bool IsLookingFor(NpcState npc, out Wdid.Core.Geometry.Vec2 lastKnown)
    {
        lastKnown = npc.LastKnownPlayerPosition ?? default;
        if (npc.LastKnownPlayerPosition is null || npc.SeesPlayer) return false;
        if (npc.Mood is not (NpcMood.Searching or NpcMood.Hostile)) return false;
        return Wdid.Core.Geometry.Vec2.Distance(npc.Position, lastKnown) > 1f;
    }

    /// <summary>Where a pursuer thinks the player is: a crossed ring at the spot and a faint line to it.</summary>
    private void DrawLastKnown(Vector2 from, Vector2 spot, Color color)
    {
        DrawLine(from, spot, Outline, 3.5f);
        DrawLine(from, spot, new Color(color, 0.8f), 1.5f);
        DrawArc(spot, 9f, 0, Mathf.Tau, 20, Outline, 4f);
        DrawArc(spot, 9f, 0, Mathf.Tau, 20, color, 2f);
        DrawLine(spot + new Vector2(-4, -4), spot + new Vector2(4, 4), color, 2f);
        DrawLine(spot + new Vector2(-4, 4), spot + new Vector2(4, -4), color, 2f);
    }

    private void DrawPulse(Vector2 centre, float radius, float grow, float phase, Color color)
    {
        var fade = 1f - phase;
        DrawArc(centre, radius + (grow * phase), 0, Mathf.Tau, 32, new Color(color, fade), 1f + (4f * fade));
    }
}
