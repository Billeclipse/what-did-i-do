namespace Wdid.Judgment;

/// <summary>
/// Filter for <see cref="ActionLog.Query"/>. All criteria are optional and combined with AND.
/// A value object so queries can be built once, logged and reused by rules.
/// </summary>
public sealed record ActionQuery
{
    /// <summary>Inclusive lower tick bound.</summary>
    public long? FromTick { get; init; }

    /// <summary>Inclusive upper tick bound.</summary>
    public long? ToTick { get; init; }

    /// <summary>Only this actor.</summary>
    public string? ActorId { get; init; }

    /// <summary>Only this action type.</summary>
    public string? ActionType { get; init; }

    /// <summary>Only records carrying this tag.</summary>
    public string? Tag { get; init; }

    /// <summary>Only records in this zone.</summary>
    public string? ZoneId { get; init; }

    /// <summary>Query matching everything.</summary>
    public static ActionQuery All { get; } = new();

    /// <summary>True if the record satisfies every set criterion.</summary>
    public bool Matches(ActionRecord record) =>
        (FromTick is null || record.Tick >= FromTick) &&
        (ToTick is null || record.Tick <= ToTick) &&
        (ActorId is null || record.ActorId == ActorId) &&
        (ActionType is null || record.ActionType == ActionType) &&
        (Tag is null || record.HasTag(Tag)) &&
        (ZoneId is null || record.ZoneId == ZoneId);
}
