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
}
