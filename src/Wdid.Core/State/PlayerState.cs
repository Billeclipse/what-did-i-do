using System.Text.Json.Serialization;
using Wdid.Core.Geometry;

namespace Wdid.Core.State;

/// <summary>Dynamic player data. Plain mutable data: systems change it, nothing else.</summary>
public sealed class PlayerState
{
    public Vec2 Position { get; set; }
    public Vec2 Facing { get; set; } = new(0, -1);

    /// <summary>Requested movement direction (from MoveCommand), persists until changed.</summary>
    public Vec2 MoveIntent { get; set; }
    public bool RunHeld { get; set; }

    /// <summary>True if the player actually moved at running speed last tick.</summary>
    public bool Running { get; set; }

    /// <summary>Breath used up by running and jumping: 0 = fresh, 1 = empty. Left out of saves while 0.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float SprintSpent { get; set; }

    /// <summary>Out of breath: no running or jumping until <see cref="SprintSpent"/> is back to 0.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Winded { get; set; }

    /// <summary>Actual velocity applied last tick.</summary>
    public Vec2 Velocity { get; set; }

    /// <summary>Standing on furniture/barrier (after a jump).</summary>
    public bool Elevated { get; set; }
    public float JumpRemaining { get; set; }
    public Vec2 JumpDirection { get; set; }
    public bool JumpCrossedBarrier { get; set; }
    public float KnockbackRemaining { get; set; }
    public Vec2 KnockbackVelocity { get; set; }

    public bool Hidden { get; set; }
    public string? HidingSpotId { get; set; }
    public float HiddenSeconds { get; set; }

    public List<string> Inventory { get; set; } = new();

    /// <summary>Autopilot path (MoveToCommand), null when inactive.</summary>
    public List<GridPos>? AutoPath { get; set; }
    public int AutoPathIndex { get; set; }
    public bool AutoRun { get; set; }
    public GridPos? AutoGoal { get; set; }

    /// <summary>Who stopped the player's last step (any movement mode), and for how long; lets NPCs in doorways give way.</summary>
    public string? BodyBlockedBy { get; set; }
    public float BodyBlockedSeconds { get; set; }

    /// <summary>Seconds the autopilot has been pushing against someone (triggers a detour).</summary>
    public float BlockedSeconds { get; set; }

    /// <summary>Zone the player stood in last tick, and for how long without leaving it.</summary>
    public string? ZoneId { get; set; }
    public float ZoneSeconds { get; set; }

    /// <summary>An inspector has checked the player's ticket: passing the gates is normal now.</summary>
    public bool TicketChecked { get; set; }

    /// <summary>The role the player wears (<c>roles.json</c>), or null when they are only themselves.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RoleId { get; set; }

    /// <summary>
    /// While changing clothes: the role being put on, or "" when taking the current one off; null when not changing.
    /// Left out of saves when null, like every role field, so states without roles serialize (and hash) as before.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ChangingTo { get; set; }

    /// <summary>Seconds until the change completes.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float ChangeRemaining { get; set; }

    /// <summary>Who is waiting to be served (an NPC id), or null when no request is open.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DutyRequesterId { get; set; }

    /// <summary>Seconds left to serve the open request before it counts as ignored.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float DutyRemaining { get; set; }

    /// <summary>Seconds until the next request may come.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float DutyCooldown { get; set; }

    /// <summary>While positive the player is serving the open request (standing still).</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public float ServeRemaining { get; set; }

    public string? LingerNpcId { get; set; }
    public float LingerSeconds { get; set; }

    [JsonIgnore]
    public bool IsChanging => ChangingTo is not null;
    [JsonIgnore]
    public bool IsServing => ServeRemaining > 0;
    [JsonIgnore]
    public bool IsJumping => JumpRemaining > 0;
    [JsonIgnore]
    public bool IsMoving => !Velocity.IsZero;
    [JsonIgnore]
    public bool IsRunning => Running;
}
