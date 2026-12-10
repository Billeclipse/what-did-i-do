namespace Wdid.Core.Config;

/// <summary>
/// The duties that come with wearing a role: someone the role serves (a customer, a passenger) who sees the player nearby
/// may ask for something, and leaving them waiting too long is an act of its own (<c>ignore_duty</c>). It is what makes a
/// role cost time and attention instead of being a free pass.
/// </summary>
public sealed record DutyConfig
{
    /// <summary>Seconds a request stays open; unserved after that, it is missed (<c>ignore_duty</c>). Per layer in <c>layers.json</c>.</summary>
    public required float Seconds { get; init; }

    /// <summary>Seconds after a request closes (served or missed) before the next one can come. Per layer in <c>layers.json</c>.</summary>
    public required float CooldownSeconds { get; init; }

    /// <summary>How close (tiles) a requester must be — and see the player — to raise a request.</summary>
    public required float RequestRadius { get; init; }

    /// <summary>
    /// Chance per second that an eligible requester raises a request (one roll per tick, however many are eligible), so
    /// requests come soon after the cooldown but not on a fixed beat.
    /// </summary>
    public required float RequestChancePerSecond { get; init; }

    /// <summary>How close (tiles) the player must stand to the requester to serve with E.</summary>
    public required float ServeRange { get; init; }

    /// <summary>Seconds serving takes; the player stands still meanwhile. Serving is never strange.</summary>
    public required float ServeSeconds { get; init; }
}
