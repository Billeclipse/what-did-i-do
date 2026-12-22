using Wdid.Core.Layers;
using Wdid.Core.Simulation;
using Wdid.Judgment;

namespace Wdid.Core.Summary;

/// <summary>The numbers of a whole run that a title can ask about, by name, read from its stays and its action log.</summary>
public static class RunStats
{
    /// <summary>Every name <see cref="Of"/> gives a number for.</summary>
    public static IReadOnlyList<string> Names { get; } = Of(Array.Empty<LayerStay>(), new ActionLog()).Keys.ToArray();

    public static IReadOnlyDictionary<string, double> Of(IReadOnlyList<LayerStay> stays, ActionLog log) => new Dictionary<string, double>
    {
        ["seconds"] = stays.Sum(s => s.Seconds),
        ["noticed"] = stays.Sum(s => s.Summary.NoticedAnomalies),
        ["hostile"] = stays.Sum(s => s.Summary.HostileEpisodes),
        ["collapses"] = stays.Sum(s => s.Summary.DreamCollapses),
        ["thrownOut"] = stays.Count(s => s.Outcome == LayerOutcome.KickedOut),
        ["changes"] = log.Query(new ActionQuery { ActionType = ActionTypes.ChangeClothes }).Count(r => !string.IsNullOrEmpty(r.Get("to"))),
        ["hides"] = stays.Sum(s => s.Summary.TimesHidden),
        ["bends"] = log.Query(new ActionQuery { ActionType = ActionTypes.Bend }).Count,
        ["gamesWon"] = stays.Sum(s => s.Summary.MiniGamesWon),
        ["gamesLost"] = stays.Sum(s => s.Summary.MiniGamesFailed),
        ["served"] = stays.Sum(s => s.Summary.DutiesServed),
        ["ignored"] = stays.Sum(s => s.Summary.DutiesMissed),
    };
}
