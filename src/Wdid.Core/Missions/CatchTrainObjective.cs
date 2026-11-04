using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Core.Missions;

/// <summary>
/// "catch_train": reach <c>zone</c> while the train is there. The train arrives when the step starts and waits
/// <c>trainWaitSeconds</c>; a missed train is replaced after <c>nextTrainSeconds</c> (time is the only cost).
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

    public void OnStart(ObjectiveConfig o, MissionState mission, long tick, IEventBus? events)
    {
        mission.TrainPresent = true;
        mission.TrainTimer = o.TrainWaitSeconds;
        events?.Publish(new TrainArrived(tick));
    }

    public void Tick(WorldContext ctx, ObjectiveConfig o)
    {
        var mission = ctx.State.Mission;
        if (mission.TrainTimer < 0) return;
        mission.TrainTimer -= ctx.Dt;
        if (mission.TrainTimer > 0) return;
        if (mission.TrainPresent)
        {
            mission.TrainPresent = false;
            mission.TrainTimer = o.NextTrainSeconds;
            mission.TrainsMissed++;
            ctx.Events.Publish(new TrainDeparted(ctx.Tick));
        }
        else
        {
            mission.TrainPresent = true;
            mission.TrainTimer = o.TrainWaitSeconds;
            ctx.Events.Publish(new TrainArrived(ctx.Tick));
        }
    }

    public bool IsMet(WorldContext ctx, ObjectiveConfig o) => ctx.State.Mission.TrainPresent && ctx.State.Player.ZoneId == o.Zone;

    public string? PriorityInteractionTarget(ObjectiveConfig o) => null;
}
