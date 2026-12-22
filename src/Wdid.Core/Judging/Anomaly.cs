using Wdid.Core.Geometry;

namespace Wdid.Core.Judging;

/// <summary>
/// A judged player action that broke a norm in the current context. Anomalies only matter once a Projection
/// perceives them (sight or, if loud enough, hearing). While the player wears a role an act can be normal for the
/// role (<see cref="Score"/> 0) and still strange to someone who saw them change (<see cref="PlainScore"/>).
/// </summary>
public sealed record Anomaly(
    long Id,
    long Tick,
    string NormId,
    string ActionType,
    double Score,
    double Loudness,
    string Reason,
    string NoticeText,
    Vec2 Position,
    string? ZoneId)
{
    /// <summary>
    /// The act judged without the role the player wore: what an NPC that knows the disguise goes by. <see cref="Score"/>
    /// is the act as the role makes it look (0 = normal for the role). Null when no role was worn.
    /// </summary>
    public double? PlainScore { get; init; }

    /// <summary>Seen where it happened although the player is hidden (changing clothes in a hiding spot).</summary>
    public bool SeenThroughCover { get; init; }

    /// <summary>The role the player wore when they did it (its real staff watch more closely), or null.</summary>
    public string? Role { get; init; }

    /// <summary>An NPC that perceives this act whether it looks or not (the customer whose request was ignored), or null.</summary>
    public string? AlwaysPerceivedBy { get; init; }

    /// <summary>The worn role's real staff notice it whenever they can see the player, whichever way they face.</summary>
    public bool NoticedByStaff { get; init; }
}
