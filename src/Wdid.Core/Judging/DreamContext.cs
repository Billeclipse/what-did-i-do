using Wdid.Core.Config;

namespace Wdid.Core.Judging;

/// <summary>
/// "What is normal right now": the mission step's expectations and the zone where the action happened.
/// This is the context the dream's norms judge against; it can be rebuilt for any logged action
/// (the step id and the worn role are stored on each record), which is what makes after-the-fact verdicts possible.
/// <see cref="Role"/> is the role the player wore, as everyone who doesn't know better sees it; null = themselves.
/// </summary>
public sealed record DreamContext(MissionStepConfig Step, ZoneConfig? Zone, Func<string, string> NameOf, RoleConfig? Role = null)
{
    /// <summary>Weight of a norm in this context: step weight × zone weight (missing = 1).</summary>
    public double WeightOf(string normId) =>
        (Step.NormWeights.TryGetValue(normId, out var s) ? s : 1.0) *
        (Zone is not null && Zone.NormWeights.TryGetValue(normId, out var z) ? z : 1.0);

    /// <summary>
    /// The base score the worn role gives <paramref name="action"/> under norm <paramref name="normId"/> (first matching
    /// override), or null when no override applies — no role, outside its home zones, or nothing listed for the act.
    /// </summary>
    public double? RoleScore(string normId, Wdid.Judgment.ActionRecord action)
    {
        if (Role is null || Zone is null || !Role.HomeZones.Contains(Zone.Id)) return null;
        foreach (var o in Role.Overrides)
        {
            if (o.Norm == normId && o.Action == action.ActionType && o.RequiredTags.All(action.HasTag) &&
                !o.ExcludedTags.Any(action.HasTag) && (o.Zones.Count == 0 || o.Zones.Contains(Zone.Id)))
                return o.Score;
        }

        return null;
    }

    /// <summary>True if the zone carries the tag.</summary>
    public bool ZoneHas(string tag) => Zone?.Tags.Contains(tag) == true;
}
