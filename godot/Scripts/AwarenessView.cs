using Godot;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Presentation;

/// <summary>
/// Makes being noticed readable without toasts, drawn over the actors from Core only (<see cref="NoticeReadout"/> and the
/// world state): a suspicion arc above every Projection's head (with a notch where it turns hostile; smaller where heads
/// crowd), an Emotes Pack "?" or "!" balloon for a moment when one turns Suspicious or Hostile (the few most relevant only),
/// the spot a searcher is heading for (its last known player position), a ring around the player
/// while anyone watches, the hiding places within reach while the dream is hostile (and the nearest one for a moment after H was pressed too far from it), and a short expanding pulse — on the player and on each witness — when a strange act is noticed,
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

    /// <summary>A crowded head (another Projection within <see cref="CrowdPixels"/>) gets a smaller arc, so arcs don't tangle.</summary>
    private const float CrowdArcScale = 0.72f;
    private const float CrowdPixels = 40f;

    /// <summary>How long a "?"/"!" balloon stays after the mood changed, and how many are shown at once.</summary>
    public const float BalloonSeconds = 2f;
    public const int MaxBalloons = 3;
    private const float BalloonGap = 30f;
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
    private NpcMood[] _moods = Array.Empty<NpcMood>();
    private long[] _balloonTick = Array.Empty<long>();
    private Vector2[] _pos = Array.Empty<Vector2>();
    private float[] _arc = Array.Empty<float>();
    private readonly int[] _picked = new int[MaxBalloons];
    private readonly Vector2[] _placed = new Vector2[MaxBalloons];

    /// <summary>Balloons drawn in the last frame (read by tests: never more than <see cref="MaxBalloons"/>).</summary>
    public int BalloonsShown { get; private set; }

    /// <summary>Number of times this view has drawn (lets tests prove drawing actually ran headless).</summary>
    public long DrawCount { get; private set; }

    /// <summary>How long the nearest hiding place stays marked after H was pressed too far from it.</summary>
    public const float PointedOutSeconds = 2f;

    private string? _pointedOut;
    private long _pointedOutTick = -1;
    private Vector2[] _marked = Array.Empty<Vector2>();

    /// <summary>Hiding places marked in the last frame; where each is: <see cref="MarkedSpot"/>.</summary>
    public int SpotsMarked { get; private set; }

    /// <summary>Position (world pixels) of a marked hiding place, <paramref name="index"/> below <see cref="SpotsMarked"/>.</summary>
    public Vector2 MarkedSpot(int index) => _marked[index];

    /// <summary>Marks a hiding place for <see cref="PointedOutSeconds"/>, whether or not anyone is hunting.</summary>
    public void PointOutSpot(string spotId)
    {
        _pointedOut = spotId;
        _pointedOutTick = _world!.State.Tick - 1;
    }

    public void Bind(World world, ActorsView actors, NoticeReadout notice)
    {
        _world = world;
        _actors = actors;
        _notice = notice;
        _marked = new Vector2[world.Config.Level.HidingSpots.Count];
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
        Track(npcs, actors);
        MarkHidingSpots();
        for (var i = 0; i < npcs.Count; i++)
        {
            var npc = npcs[i];
            if (lookup[npc.Id].Contact) continue;
            var pos = _pos[i];
            if (IsLookingFor(npc, out var lastKnown)) DrawLastKnown(pos, Palette.ToPixels(lastKnown), Palette.Mood(npc.Mood));
            if (alarm < 1f && notice.AlarmedBy(i) is var by and >= 0)
            {
                var from = actors.PixelPosition(npcs[by].Id, npcs[by].Position);
                DrawLine(from, pos, new Color(Palette.Alarm, 0.8f * (1f - alarm)), 2f);
                DrawPulse(pos, 11f, 10f, alarm, Palette.Alarm);
            }

            DrawSuspicion(npc, pos, _arc[i]);
            if (pulse >= 1f || !notice.IsWitness(i)) continue;
            DrawPulse(pos, 11f, 16f, pulse, pulseColor);
            if (notice.IsShocked(i)) DrawPulse(pos, 11f, 34f, pulse, Palette.Alarm);
        }

        var player = actors.PixelPosition(ActorIds.Player, state.Player.Position);
        DrawBalloons(npcs, player);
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

    /// <summary>
    /// Hunted and in the open: hiding places within <c>hiding.markRange</c> tiles get a pulsing ring and an arrow, so H is
    /// pressed next to one instead of anywhere. So does the one that was just pointed out.
    /// </summary>
    private void MarkHidingSpots()
    {
        SpotsMarked = 0;
        var player = _world!.State.Player;
        if (player.Hidden) return;
        var hunted = _world.State.Dream.IsHostile;
        var pointing = Phase(_world, _pointedOutTick, _actors!.Alpha, PointedOutSeconds) < 1f;
        if (!hunted && !pointing) return;
        var range = _world.Config.Balance.Hiding.MarkRange;
        var spots = _world.Config.Level.HidingSpots;
        var beat = 0.5f + (0.5f * MathF.Sin((_world.State.Tick + _actors.Alpha) * _world.TickSeconds * 6f));
        for (var i = 0; i < spots.Count; i++)
        {
            var centre = new Wdid.Core.Geometry.GridPos(spots[i].X, spots[i].Y).Center;
            if (!(pointing && spots[i].Id == _pointedOut) && !(hunted && Wdid.Core.Geometry.Vec2.Distance(centre, player.Position) <= range)) continue;
            var at = Palette.ToPixels(centre);
            _marked[SpotsMarked++] = at;
            DrawCircle(at, 20f, new Color(Palette.Refuge, 0.14f + (0.12f * beat)));
            DrawArc(at, 20f + (4f * beat), 0, Mathf.Tau, 32, Outline, 6f);
            DrawArc(at, 20f + (4f * beat), 0, Mathf.Tau, 32, Palette.Refuge, 3f);
            var tip = at - new Vector2(0, 28f + (6f * beat));
            DrawLine(tip, tip + new Vector2(-8f, -9f), Outline, 7f);
            DrawLine(tip, tip + new Vector2(8f, -9f), Outline, 7f);
            DrawLine(tip, tip + new Vector2(-8f, -9f), Palette.Refuge, 4f);
            DrawLine(tip, tip + new Vector2(8f, -9f), Palette.Refuge, 4f);
        }
    }

    private void DrawSuspicion(NpcState npc, Vector2 pos, float radius)
    {
        var fill = Math.Clamp(npc.Suspicion, 0f, 1f);
        if (fill <= 0.005f) return; // nobody at 0 carries an arc: an empty track over every head hides the few that matter
        var scale = radius / ArcRadius;
        DrawArc(pos, radius, ArcStart, ArcStart + ArcSpan, 20, ArcBack, ArcTrackWidth * scale);
        DrawArc(pos, radius, ArcStart, ArcStart + ArcSpan, 20, ArcTrack, ArcFillWidth * scale);
        DrawArc(pos, radius, ArcStart, ArcStart + (ArcSpan * fill), 20, Palette.Mood(npc.Mood), ArcFillWidth * scale);
        var hostileAt = ArcStart + (ArcSpan * _world!.Config.Balance.States.HostileEnter);
        var dir = new Vector2(MathF.Cos(hostileAt), MathF.Sin(hostileAt));
        DrawLine(pos + (dir * (radius - (6f * scale))), pos + (dir * (radius + (6f * scale))), Notch, 2f);
    }

    /// <summary>
    /// Positions, crowding and mood changes, once per frame into reused arrays (they grow only when the cast changes). A
    /// Projection that turns Suspicious or Hostile gets a balloon from that tick.
    /// </summary>
    private void Track(List<NpcState> npcs, ActorsView actors)
    {
        if (_moods.Length != npcs.Count)
        {
            _moods = new NpcMood[npcs.Count];
            _balloonTick = new long[npcs.Count];
            _pos = new Vector2[npcs.Count];
            _arc = new float[npcs.Count];
            Array.Fill(_balloonTick, -1);
        }

        for (var i = 0; i < npcs.Count; i++)
        {
            _pos[i] = actors.PixelPosition(npcs[i].Id, npcs[i].Position);
            var mood = npcs[i].Mood;
            if (mood == _moods[i]) continue;
            _moods[i] = mood;
            _balloonTick[i] = mood is NpcMood.Suspicious or NpcMood.Hostile ? _world!.State.Tick - 1 : -1;
        }

        for (var i = 0; i < npcs.Count; i++)
        {
            _arc[i] = ArcRadius;
            for (var j = 0; j < npcs.Count; j++)
            {
                if (j == i || _pos[i].DistanceSquaredTo(_pos[j]) > CrowdPixels * CrowdPixels) continue;
                _arc[i] = ArcRadius * CrowdArcScale;
                break;
            }
        }
    }

    /// <summary>
    /// The "?"/"!" balloons: only for a fresh change of mood (fading out over <see cref="BalloonSeconds"/>), at most
    /// <see cref="MaxBalloons"/> — the most suspicious first, the nearest breaking ties — and never two in one spot.
    /// </summary>
    private void DrawBalloons(List<NpcState> npcs, Vector2 player)
    {
        BalloonsShown = 0;
        var lookup = _world!.Context.Lookup.Npcs;
        for (var k = 0; k < MaxBalloons; k++)
        {
            var best = -1;
            var bestScore = float.MinValue;
            for (var i = 0; i < npcs.Count; i++)
            {
                if (_balloonTick[i] < 0 || lookup[npcs[i].Id].Contact || Taken(i, k)) continue;
                if (Phase(_world, _balloonTick[i], _actors!.Alpha, BalloonSeconds) >= 1f) continue;
                var score = (npcs[i].Suspicion * 100f) - (_pos[i].DistanceTo(player) / Palette.Tile);
                if (score <= bestScore) continue;
                best = i;
                bestScore = score;
            }

            _picked[k] = best;
            if (best < 0) break;
            var top = _pos[best] - new Vector2(0, _arc[best] + 18f);
            if (Crowds(top)) continue; // another, more relevant balloon is already there
            var phase = Phase(_world, _balloonTick[best], _actors!.Alpha, BalloonSeconds);
            var fade = Math.Clamp((1f - phase) * 4f, 0f, 1f); // full for the first 1.5 s, then out
            var region = npcs[best].Mood == NpcMood.Hostile ? BalloonHostile : BalloonSuspicious;
            DrawTextureRectRegion(_balloons, new Rect2(top - new Vector2(16f, 16f), new Vector2(32f, 32f)), region, new Color(1, 1, 1, fade));
            _placed[BalloonsShown++] = top;
        }
    }

    private bool Taken(int npc, int upTo)
    {
        for (var k = 0; k < upTo; k++)
            if (_picked[k] == npc) return true;
        return false;
    }

    private bool Crowds(Vector2 at)
    {
        for (var k = 0; k < BalloonsShown; k++)
            if (_placed[k].DistanceSquaredTo(at) < BalloonGap * BalloonGap) return true;
        return false;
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
