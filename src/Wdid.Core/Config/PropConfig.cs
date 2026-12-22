namespace Wdid.Core.Config;

/// <summary>An interactable or bendable object (counter, lamp post…).</summary>
public sealed record PropConfig
{
    public required string Id { get; init; }
    public required string Kind { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }

    /// <summary>Action id recorded when interacting (e.g. "order_coffee"); null = not interactable.</summary>
    public string? Interaction { get; init; }

    /// <summary>Item id given to the player on interaction (once).</summary>
    public string? GivesItem { get; init; }
    public string? GivesItemName { get; init; }
    public bool Bendable { get; init; }

    /// <summary>Queue rule: interacting counts as cutting the queue unless the player waited <see cref="QueueSeconds"/> in this zone.</summary>
    public string? QueueZone { get; init; }
    public float QueueSeconds { get; init; }

    /// <summary>Action recorded when the player does not wait their turn (judged by the norms, e.g. "cut_queue").</summary>
    public string? ImpatientAction { get; init; }

    /// <summary>Whoever holds what it gives has been served: using it again does nothing, so one pushed-in order is one act.</summary>
    public bool ServesOnce { get; init; }

    /// <summary>A locked container: items with <c>lockedBy</c> = this prop can't be taken until it is unlocked.</summary>
    public bool Locked { get; init; }

    /// <summary>Item that unlocks it (e.g. the chef's key); null = no key exists.</summary>
    public string? UnlockItem { get; init; }

    /// <summary>Bending the prop (the dream ability) forces it open.</summary>
    public bool BendUnlocks { get; init; }

    /// <summary>Bending it does nothing but make noise (set per layer by <c>layers.json</c> "bendProof").</summary>
    public bool ResistsBend { get; init; }
}
