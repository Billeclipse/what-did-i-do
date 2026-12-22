namespace Wdid.Core.Config;

/// <summary>
/// What the dream says after a loss (<c>hints.json</c>, milestone P2). The game never explains a rule up front: the player
/// tries, loses, and is told what turned the dream and one hint about it. Which hint is decided by <c>HintChooser</c>.
/// </summary>
public sealed record HintsConfig
{
    /// <summary>How long the blackout lasts when it carries a hint; from <c>pressure.blackoutSeconds</c> on, a key ends it.</summary>
    public required float Seconds { get; init; }

    /// <summary>Lines per cause (ids: <c>HintCauses</c>), in the order they are given: a nudge, then the plain rule.</summary>
    public required IReadOnlyDictionary<string, IReadOnlyList<string>> Causes { get; init; }

    /// <summary>
    /// Only the keys that act (E, Space, Enter) end the hint. False (recordings from before V1): any key does, also the
    /// walking key still held from the chase.
    /// </summary>
    public bool OnlyActKeysClose { get; init; }

    /// <summary>
    /// The hint is about the act named above it or about the escape, never about something else that was also seen. False:
    /// as it was before V1.
    /// </summary>
    public bool FitsLoss { get; init; }

    /// <summary>What is said to have turned the dream when nobody had noticed anything (a hunter simply found the player).</summary>
    public string? NothingNoticed { get; init; }
}
