namespace Wdid.Core.Config;

/// <summary>Walk to a tile, then do an activity there for a while.</summary>
public sealed record RoutineStepConfig
{
    public required int X { get; init; }
    public required int Y { get; init; }
    public required float Wait { get; init; }
    public required string Activity { get; init; }

    /// <summary>Optional direction (x, y) the NPC faces while doing the activity (e.g. the chef facing the stove).</summary>
    public float FaceX { get; init; }
    public float FaceY { get; init; }

    /// <summary>
    /// A hiding spot (id) next to this tile that is searched when the wait ends: whoever hides there is found. An NPC with
    /// such a step is a hunter: it looks for the player on its rounds, suspicious or not.
    /// </summary>
    public string? Inspect { get; init; }
}
