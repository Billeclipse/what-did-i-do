namespace Wdid.Presentation;

/// <summary>The loops that lie under everything: one per place, and two for how the dream feels about you.</summary>
public enum BedId
{
    Title, Cafe, Night, Drone,

    /// <summary>Grows with Dream Tension.</summary>
    Tension,

    /// <summary>Takes over from <see cref="Tension"/> while the dream is hostile.</summary>
    Hostile,
}
