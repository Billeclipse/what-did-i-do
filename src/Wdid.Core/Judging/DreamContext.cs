using Wdid.Core.Config;

namespace Wdid.Core.Judging;

/// <summary>
/// "What is normal right now": the mission step's expectations and the zone where the action happened.
/// This is the context the dream's norms judge against; it can be rebuilt for any logged action
/// (the step id is stored on each record), which is what makes after-the-fact verdicts possible.
/// </summary>
public sealed record DreamContext(MissionStepConfig Step, ZoneConfig? Zone, Func<string, string> NameOf)
{
    /// <summary>Weight of a norm in this context: step weight × zone weight (missing = 1).</summary>
    public double WeightOf(string normId) =>
        (Step.NormWeights.TryGetValue(normId, out var s) ? s : 1.0) *
        (Zone is not null && Zone.NormWeights.TryGetValue(normId, out var z) ? z : 1.0);

    /// <summary>True if the zone carries the tag.</summary>
    public bool ZoneHas(string tag) => Zone?.Tags.Contains(tag) == true;
}
