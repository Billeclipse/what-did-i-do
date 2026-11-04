using Wdid.Core.Geometry;

namespace Wdid.Core.Judging;

/// <summary>
/// A judged player action that broke a norm in the current context. Anomalies only matter once a Projection
/// perceives them (sight or, if loud enough, hearing).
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
    string? ZoneId);
