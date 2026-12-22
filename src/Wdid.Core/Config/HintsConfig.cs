namespace Wdid.Core.Config;

/// <summary>
/// What the dream says after a loss (<c>hints.json</c>, milestone P2). The game never explains a rule up front: the player
/// tries, loses, and is told what turned the dream and one hint about it. Which hint is decided by <c>HintChooser</c>.
/// </summary>
public sealed record HintsConfig
{
    /// <summary>How long the blackout lasts when it carries a hint; from <c>pressure.blackoutSeconds</c> on, any key ends it.</summary>
    public required float Seconds { get; init; }

    /// <summary>Lines per cause (ids: <c>HintCauses</c>), in the order they are given: a nudge, then the plain rule.</summary>
    public required IReadOnlyDictionary<string, IReadOnlyList<string>> Causes { get; init; }

    /// <summary>What is said to have turned the dream when nobody had noticed anything (a hunter simply found the player).</summary>
    public string? NothingNoticed { get; init; }
}
