namespace Wdid.Core.Config;

/// <summary>
/// What completes a mission step. <see cref="Type"/> is one of: "interact" (with prop/NPC <see cref="Target"/>),
/// "hold_item" (<see cref="Item"/> in inventory), "reach_zone" (<see cref="Zone"/>, optionally holding <see cref="Item"/>),
/// "catch_train" (reach <see cref="Zone"/> while the train is there), "give_item" (<see cref="Item"/> to NPC <see cref="Target"/>).
/// </summary>
public sealed record ObjectiveConfig
{
    public required string Type { get; init; }
    public string? Target { get; init; }
    public string? Zone { get; init; }
    public string? Item { get; init; }

    /// <summary>catch_train: seconds the train waits once the step starts.</summary>
    public float TrainWaitSeconds { get; init; }

    /// <summary>catch_train: seconds until the next train if the player missed it (time is the only cost).</summary>
    public float NextTrainSeconds { get; init; }
}
