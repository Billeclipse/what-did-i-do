namespace Wdid.Judgment;

/// <summary>
/// One thing an actor did (or that happened to the world), as plain data.
/// It is the shared vocabulary between a game and its judges: games append records, rules read them.
/// Nothing in here is game-specific; meaning lives in <see cref="ActionType"/>, <see cref="Tags"/> and <see cref="Properties"/>.
/// </summary>
/// <param name="Tick">Simulation tick when the action happened (monotonic within one log).</param>
/// <param name="ActorId">Who did it (e.g. "player", an NPC id, or "world" for system events).</param>
/// <param name="ActionType">Stable action id, e.g. "run", "take_item".</param>
/// <param name="Tags">Free tags used for filtering, e.g. "over_barrier", "restricted".</param>
/// <param name="ZoneId">Zone/area id where it happened, if the game has zones.</param>
/// <param name="Position">Where it happened.</param>
/// <param name="Properties">Free-form key/value data (numbers are stored invariant-culture formatted).</param>
public sealed record ActionRecord(
    long Tick,
    string ActorId,
    string ActionType,
    IReadOnlyList<string> Tags,
    string? ZoneId,
    ActionPosition Position,
    IReadOnlyDictionary<string, string> Properties)
{
    private static readonly IReadOnlyDictionary<string, string> NoProperties = new Dictionary<string, string>();

    /// <summary>Convenience factory for records without tags/properties.</summary>
    public static ActionRecord Create(long tick, string actorId, string actionType, string? zoneId = null,
        ActionPosition position = default, IEnumerable<string>? tags = null,
        IReadOnlyDictionary<string, string>? properties = null) =>
        new(tick, actorId, actionType, tags?.ToArray() ?? Array.Empty<string>(), zoneId, position, properties ?? NoProperties);

    /// <summary>True when the record carries the given tag (ordinal comparison).</summary>
    public bool HasTag(string tag) => Tags.Contains(tag, StringComparer.Ordinal);

    /// <summary>Reads a string property, or null.</summary>
    public string? Get(string key) => Properties.TryGetValue(key, out var v) ? v : null;

    /// <summary>Reads a numeric property (invariant culture), or <paramref name="fallback"/>.</summary>
    public double GetNumber(string key, double fallback = 0) =>
        Properties.TryGetValue(key, out var v) && double.TryParse(v, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : fallback;

    /// <summary>
    /// Value equality that also compares the tag list and property map by content
    /// (the compiler-generated equality compares those by reference).
    /// </summary>
    public bool ContentEquals(ActionRecord? other) =>
        other is not null && Tick == other.Tick && ActorId == other.ActorId && ActionType == other.ActionType &&
        ZoneId == other.ZoneId && Position == other.Position && Tags.SequenceEqual(other.Tags) &&
        Properties.Count == other.Properties.Count &&
        Properties.All(kv => other.Properties.TryGetValue(kv.Key, out var v) && v == kv.Value);
}
