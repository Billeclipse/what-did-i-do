using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Core.Missions;

/// <summary>
/// "catch_train": reach <c>zone</c> while the train is there. Unless an earlier step started the schedule, the train arrives
/// when this step starts and waits <c>trainWaitSeconds</c>; a missed train is replaced after <c>nextTrainSeconds</c>.
/// </summary>
public sealed class CatchTrainObjective : IMissionObjective
{
    public const string TypeId = "catch_train";

    public string Type => TypeId;

    public IEnumerable<string> Validate(ObjectiveConfig o, ObjectiveValidation v)
    {
        foreach (var e in v.RequireReachableZone(o.Zone)) yield return e;
        if (o.TrainWaitSeconds <= 0) yield return v.Error("needs objective.trainWaitSeconds > 0.");
        if (o.NextTrainSeconds <= 0) yield return v.Error("needs objective.nextTrainSeconds > 0.");
    }

    public IEnumerable<GridPos> GoalTiles(ObjectiveConfig o, ObjectiveValidation v) => v.ReachableZoneTiles(o.Zone);

    /// <summary>Starts the schedule unless an earlier step already did (<c>startTrain</c>), so the clock keeps running.</summary>
    public void OnStart(ObjectiveConfig o, MissionState mission, long tick, IEventBus? events) =>
        MissionSystem.StartTrain(mission, o.TrainWaitSeconds, o.NextTrainSeconds, tick, events);

    /// <summary>The departure clock itself is run by the mission system (it may start before this step).</summary>
    public void Tick(WorldContext ctx, ObjectiveConfig o)
    {
    }

    public bool IsMet(WorldContext ctx, ObjectiveConfig o) => ctx.State.Mission.TrainPresent && ctx.State.Player.ZoneId == o.Zone;

    public string? PriorityInteractionTarget(ObjectiveConfig o) => null;
}
