using System.Text.Json.Serialization;
using Wdid.Core.Geometry;

namespace Wdid.Core.State;

/// <summary>Dynamic data of one Projection (static traits stay in <c>NpcConfig</c>).</summary>
public sealed class NpcState
{
    public required string Id { get; set; }
    public Vec2 Position { get; set; }
    public Vec2 Facing { get; set; } = new(0, 1);
    public NpcMood Mood { get; set; } = NpcMood.Friendly;
    public float MoodSeconds { get; set; }
    public float Suspicion { get; set; }

    /// <summary>Seconds since this NPC last perceived an anomaly (drives decay delay).</summary>
    public float QuietSeconds { get; set; }

    public int RoutineIndex { get; set; }
    public bool Waiting { get; set; }
    public float WaitRemaining { get; set; }
    public string Activity { get; set; } = "idle";

    public List<GridPos> Path { get; set; } = new();
    public int PathIndex { get; set; }
    public GridPos? PathGoal { get; set; }
    public float RepathCooldown { get; set; }

    /// <summary>Current movement speed (set by behaviour, applied by movement).</summary>
    public float Speed { get; set; }

    public bool SeesPlayer { get; set; }

    /// <summary>Where the NPC looked from in the last perception pass (the drawn cone uses exactly this).</summary>
    public Vec2 EyePosition { get; set; }
    public Vec2 EyeFacing { get; set; }

    /// <summary>Vision range and half-angle used in that pass (they depend on the zone the NPC stands in).</summary>
    public float EyeRange { get; set; }
    public float EyeHalfAngle { get; set; }

    /// <summary>How many strange things this NPC noticed recently (fading); makes it react faster to the next one.</summary>
    public float Wariness { get; set; }

    /// <summary>Last noticed action type and tick: samples of one continuous act (running…) count as one act for wariness.</summary>
    public string? LastNoticedAction { get; set; }
    public long LastNoticedTick { get; set; } = -1;

    /// <summary>
    /// This NPC saw the player change clothes in this layer: no role fools it any more (it judges the player by their own
    /// norms, and more harshly). Left out of saves while false.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool KnowsDisguise { get; set; }

    /// <summary>Seconds the NPC has been unable to take its next step because someone is in the way.</summary>
    public float BlockedSeconds { get; set; }

    /// <summary>While positive the NPC has stepped aside to let someone pass and does nothing else.</summary>
    public float GiveWayRemaining { get; set; }

    /// <summary>Whom the current give-way is for (actor id): the NPC keeps clearing that actor's way.</summary>
    public string? GiveWayFor { get; set; }

    /// <summary>Who blocked the last step (actor id), or null.</summary>
    public string? BlockedBy { get; set; }
    public float UnseenSeconds { get; set; }
    public Vec2? LastKnownPlayerPosition { get; set; }
    public List<string> SearchQueue { get; set; } = new();
    public string? InspectingSpotId { get; set; }
    public float InspectRemaining { get; set; }
    public bool SearchPrepared { get; set; }
    public float AttackCooldown { get; set; }

    /// <summary>An inspector is checking the player's ticket (seconds left).</summary>
    public float TicketCheckRemaining { get; set; }

    /// <summary>After the path: step straight towards this point (closing the last gap to someone off the grid).</summary>
    public Vec2? DirectTarget { get; set; }

    /// <summary>
    /// Seconds the direct step towards <see cref="DirectTarget"/> has made no progress while still out of attack range
    /// (wedged against a corner or someone's tile); the chaser re-plans once this passes the blocked-repath time.
    /// </summary>
    public float DirectStuckSeconds { get; set; }

    /// <summary>Tile of the target the current approach path was planned for (re-plan when it changes).</summary>
    public GridPos? ApproachTargetTile { get; set; }

    [JsonIgnore]
    public bool HasPath => PathIndex < Path.Count;
}
