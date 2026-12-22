namespace Wdid.Core.Simulation;

/// <summary>Tile/zone/action tags with built-in meaning in the simulation (everything else is free data).</summary>
public static class WellKnownTags
{
    /// <summary>Zone tag: only staff may path here.</summary>
    public const string Restricted = "restricted";

    /// <summary>Tile tag: standing on it counts as standing on furniture.</summary>
    public const string Furniture = "furniture";

    /// <summary>Tile tag: jumping across it counts as jumping the barrier.</summary>
    public const string Barrier = "barrier";

    /// <summary>Tile tag: a ticket gate (passing it without a checked ticket is dodging the fare).</summary>
    public const string Gate = "gate";

    /// <summary>Jump action tags.</summary>
    public const string OverBarrier = "over_barrier";
    public const string OntoFurniture = "onto_furniture";

    /// <summary>Take-item tag: taken from someone's pocket.</summary>
    public const string Pickpocket = "pickpocket";

    /// <summary>On an action seen where it happens although the player is hidden (changing clothes in a hiding spot).</summary>
    public const string ThroughCover = "through_cover";

    /// <summary>
    /// On an action the real staff of the worn role always notice when they can see the player, whichever way they face
    /// (a colleague leaving a customer waiting).
    /// </summary>
    public const string StaffNotice = "staff_notice";
}
