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
}
