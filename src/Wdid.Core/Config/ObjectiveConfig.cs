namespace Wdid.Core.Config;

/// <summary>
/// What completes a mission step: <see cref="Type"/> names an objective registered in <c>Missions.ObjectiveRegistry</c>
/// (interact, hold_item, reach_zone, catch_train, give_item), which also defines which of the other fields it needs.
/// </summary>
public sealed record ObjectiveConfig
{
    public required string Type { get; init; }
    public string? Target { get; init; }
    public string? Zone { get; init; }
    public string? Item { get; init; }

    /// <summary>
    /// reach_zone: instead of one <see cref="Zone"/>, anywhere but in these zones. A chase can end anywhere, and a step
    /// that wants one place on the way may already lie behind the player when it does.
    /// </summary>
    public IReadOnlyList<string> Outside { get; init; } = Array.Empty<string>();

    /// <summary>catch_train: seconds the train waits once the step starts.</summary>
    public float TrainWaitSeconds { get; init; }

    /// <summary>catch_train: seconds until the next train if the player missed it (time is the only cost).</summary>
    public float NextTrainSeconds { get; init; }
}
