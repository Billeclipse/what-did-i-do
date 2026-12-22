namespace Wdid.Core.Config;

/// <summary>A Projection: where it starts, its traits and its daily routine.</summary>
public sealed record NpcConfig
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }

    /// <summary>0..1: how strongly perceived anomalies raise this NPC's suspicion.</summary>
    public required float Alertness { get; init; }
    public required float WalkSpeed { get; init; }

    /// <summary>Staff may path through restricted zones.</summary>
    public bool Staff { get; init; }

    /// <summary>Mission contact: never gets suspicious.</summary>
    public bool Contact { get; init; }

    /// <summary>Ticket inspector: Interact to have your ticket checked; walking through a gate without that is "dodge_fare".</summary>
    public bool ChecksTickets { get; init; }
    public required IReadOnlyList<RoutineStepConfig> Routine { get; init; }

    /// <summary>Searches hiding spots on its daily rounds (views show it with a lantern).</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Hunts => Routine.Any(s => s.Inspect is not null);
}
