namespace Wdid.Core.Config;

/// <summary>Bodies of Projections and how actors get around each other.</summary>
public sealed record CollisionConfig
{
    /// <summary>Radius of an NPC body (the player's is <c>player.radius</c>). Bodies never overlap.</summary>
    public required float NpcRadius { get; init; }

    /// <summary>After being blocked this long, an actor re-plans its path around occupied tiles.</summary>
    public required float BlockedRepathSeconds { get; init; }

    /// <summary>A calm NPC that cannot get round someone steps aside and waits this long before trying again.</summary>
    public required float GiveWaySeconds { get; init; }

    /// <summary>Hidden or blocked: a searching NPC inspects a hiding spot from within this distance.</summary>
    public required float InspectRange { get; init; }
}
