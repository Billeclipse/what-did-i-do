using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Core.Missions;

/// <summary>
/// One kind of mission objective ("interact", "give_item"…). Each kind validates its own config, starts itself and decides
/// when it is met, so new objective types are added by registering one class in <see cref="ObjectiveRegistry"/> —
/// the mission system and the validator never switch on type names.
/// </summary>
public interface IMissionObjective
{
    /// <summary>The <c>objective.type</c> value in mission JSON.</summary>
    string Type { get; }

    /// <summary>Problems with this objective's config (missing fields, unknown or unreachable targets…).</summary>
    IEnumerable<string> Validate(ObjectiveConfig objective, ObjectiveValidation validation);

    /// <summary>Called when the step starts (also for step 0 of a fresh run, when <paramref name="events"/> is null).</summary>
    void OnStart(ObjectiveConfig objective, MissionState mission, long tick, IEventBus? events);

    /// <summary>Called every tick while the step is active, before <see cref="IsMet"/>.</summary>
    void Tick(WorldContext ctx, ObjectiveConfig objective);

    /// <summary>True when the step is done. May perform the completing act (e.g. hand over the item).</summary>
    bool IsMet(WorldContext ctx, ObjectiveConfig objective);

    /// <summary>An interaction target that must win over everything else in reach while this step is active, or null.</summary>
    string? PriorityInteractionTarget(ObjectiveConfig objective);

    /// <summary>
    /// Reachable tiles where the player stands when the step completes (in reach of the target, inside the zone…). The
    /// validator uses them to check that no checkpoint is closer to the goal than where the step starts. Empty = unknown,
    /// which skips that check from this step on.
    /// </summary>
    IEnumerable<GridPos> GoalTiles(ObjectiveConfig objective, ObjectiveValidation validation) => Array.Empty<GridPos>();
}
