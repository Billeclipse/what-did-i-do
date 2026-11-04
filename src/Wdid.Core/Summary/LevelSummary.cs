using Wdid.Judgment;

namespace Wdid.Core.Summary;

/// <summary>
/// End-of-level facts, derived only from the action log. Deliberately no verdict yet: <see cref="Replay"/> (the whole
/// log re-judged by the dream's norms) and the raw numbers are the inputs a future post-game verdict will use.
/// </summary>
public sealed record LevelSummary
{
    public required double MissionSeconds { get; init; }
    public required int Anomalies { get; init; }
    public required int NoticedAnomalies { get; init; }
    public required AnomalyHighlight? Strangest { get; init; }
    /// <summary>Up to three distinct strangest acts (noticed ones first).</summary>
    public required IReadOnlyList<AnomalyHighlight> TopAnomalies { get; init; }
    public required IReadOnlyDictionary<string, int> AnomaliesByNorm { get; init; }
    public required int HostileEpisodes { get; init; }
    public required int DreamCollapses { get; init; }
    public required double SecondsHidden { get; init; }
    public required int TimesHidden { get; init; }
    public required int MiniGamesWon { get; init; }
    public required int MiniGamesFailed { get; init; }

    /// <summary>Every player action of the run re-judged by the norms (context rebuilt per record).</summary>
    public required JudgmentReport Replay { get; init; }
}
