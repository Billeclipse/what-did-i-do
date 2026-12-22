using Wdid.Core.Summary;
using Wdid.Judgment;

namespace Wdid.Core.Layers;

/// <summary>
/// One stay in a layer as numbers: its window of the action log, how it ended, how long it took and what happened in it.
/// The per-layer line of SimRunner, the balance tests and the end screens all read this, so they cannot disagree.
/// </summary>
/// <param name="Layer">1-based layer number.</param>
/// <param name="Name">The layer's name.</param>
/// <param name="FromTick">First tick of the stay.</param>
/// <param name="ToTick">Last tick of the stay (inclusive; the current tick while in progress).</param>
/// <param name="Outcome">How it ended.</param>
/// <param name="Seconds">Time until the mission was finished, or — otherwise — the length of the stay so far.</param>
/// <param name="FirstHostileSeconds">When, measured from the start of the stay, the dream first turned hostile; null = never.</param>
/// <param name="Summary">The level summary of this stay alone.</param>
/// <param name="Carry">The verdict tier of the layer above that this stay was played under, or null.</param>
/// <param name="Verdict">The dream's verdict on this stay so far (final once the stay is over); null for data without verdicts.</param>
public sealed record LayerStay(int Layer, string Name, long FromTick, long ToTick, LayerOutcome Outcome, double Seconds,
    double? FirstHostileSeconds, LevelSummary Summary, string? Carry, Verdict? Verdict);
