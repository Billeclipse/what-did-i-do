using Wdid.Core.Geometry;

namespace Wdid.Core.State;

/// <summary>
/// Where a Projection was and what it was doing when the mission step began, so a collapse can rewind the town with the
/// step. What it thinks of the player (suspicion, wariness, a known disguise) is deliberately not part of it.
/// </summary>
public sealed class NpcCheckpoint
{
    public required string Id { get; set; }
    public Vec2 Position { get; set; }
    public Vec2 Facing { get; set; }
    public int RoutineIndex { get; set; }
    public bool Waiting { get; set; }
    public float WaitRemaining { get; set; }
    public string Activity { get; set; } = "idle";
}
