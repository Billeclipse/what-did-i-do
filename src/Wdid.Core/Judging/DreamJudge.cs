using Wdid.Core.Config;
using Wdid.Judgment;

namespace Wdid.Core.Judging;

/// <summary>Builds the dream's <see cref="Judge{TContext}"/> from the configured norms.</summary>
public static class DreamJudge
{
    /// <summary>All norms as rules; per action the strongest finding defines the overall score (Max).</summary>
    public static Judge<DreamContext> Create(NormsConfig norms) =>
        new(norms.Norms.Select(n => new NormRule(n)), JudgmentAggregation.Max);

    /// <summary>
    /// Rebuilds the context that applied when <paramref name="record"/> happened (step id and worn role stored on the
    /// record, zone from the record). Falls back to <paramref name="fallbackStep"/> when the record has no step.
    /// </summary>
    public static DreamContext ContextFor(ActionRecord record, GameConfig config, MissionStepConfig fallbackStep,
        Func<string, string> nameOf)
    {
        var stepId = record.Get("step");
        var step = config.Mission.Steps.FirstOrDefault(s => s.Id == stepId) ?? fallbackStep;
        var zone = config.Level.Zones.FirstOrDefault(z => z.Id == record.ZoneId);
        var role = record.Get("role") is { } roleId ? config.Roles?.Roles.FirstOrDefault(r => r.Id == roleId) : null;
        return new DreamContext(step, zone, nameOf, role);
    }
}
