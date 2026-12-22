using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Missions;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Advances the mission: lets the current step's objective (from the <see cref="ObjectiveRegistry"/>) tick and decide
/// whether it is met, moves to the next step (which changes what is "normal") and sets that step's respawn checkpoint.
/// </summary>
public sealed class MissionSystem : IWorldSystem
{
    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        var mission = ctx.State.Mission;
        if (mission.Completed) return;
        var train = TrainTraffic.Of(ctx.Config.Mission.Train, mission);
        Advance(ctx, mission);
        if (!mission.Completed) TrainTraffic.Update(ctx, train);
    }

    private static void Advance(WorldContext ctx, MissionState mission)
    {
        mission.StepSeconds += ctx.Dt;
        var step = ctx.CurrentStep;
        UpdateTrain(ctx, mission);
        ctx.Objectives.Get(step.Objective.Type).Tick(ctx, step.Objective);

        if (IsBlocked(ctx)) return;

        // Several steps may complete in one tick (e.g. the briefcase was already taken before it was asked for).
        var guard = ctx.Config.Mission.Steps.Count;
        while (!mission.Completed && guard-- > 0 && ctx.Objectives.Get(ctx.CurrentStep.Objective.Type).IsMet(ctx, ctx.CurrentStep.Objective))
            CompleteStep(ctx, mission);
    }

    /// <summary>
    /// True while the dream is hostile and therefore no step completes, whatever the player does: they have to break line
    /// of sight and let the town calm down first. What they did meanwhile (an item taken) counts once it is calm.
    /// </summary>
    public static bool IsBlocked(WorldContext ctx) => ctx.Balance.Pressure.HostileBlocksMission && ctx.State.Dream.IsHostile;

    /// <summary>Initialises step 0 for a fresh run.</summary>
    public static void Begin(GameConfig config, WorldState state, ObjectiveRegistry objectives)
    {
        state.Mission.StepIndex = 0;
        StartStep(config, config.Mission.Steps[0], state, objectives, 0, null);
    }

    /// <summary>Where the player respawns if the dream collapses during <paramref name="step"/>.</summary>
    public static Vec2 CheckpointOf(MissionStepConfig step) => new GridPos(step.CheckpointX, step.CheckpointY).Center;

    private static void StartStep(GameConfig config, MissionStepConfig step, WorldState state, ObjectiveRegistry objectives, long tick, IEventBus? events)
    {
        var mission = state.Mission;
        mission.StepSeconds = 0;
        mission.Checkpoint = CheckpointOf(step);
        mission.CheckpointInventory = state.Player.Inventory.ToList();
        mission.CheckpointRoleId = state.Player.RoleId;
        mission.CheckpointProps = state.Props.Select(p => p.Copy()).ToList();
        mission.CheckpointItems = state.Items.Select(i => i.Copy()).ToList();
        mission.CheckpointNpcs = !config.Balance.Pressure.CollapseReturnsNpcs ? null : state.Everyone.Select(n => new NpcCheckpoint
        {
            Id = n.Id, Position = n.Position, Facing = n.Facing, RoutineIndex = n.RoutineIndex,
            Waiting = n.Waiting, WaitRemaining = n.WaitRemaining, Activity = n.Activity,
        }).ToList();
        if (step.StartTrain is { } train) StartTrain(mission, train.WaitSeconds, train.NextTrainSeconds, tick, events);
        objectives.Get(step.Objective.Type).OnStart(step.Objective, mission, tick, events);
    }

    /// <summary>Puts a train at the platform and starts the departure clock (a schedule already running is kept).</summary>
    public static void StartTrain(MissionState mission, float waitSeconds, float nextSeconds, long tick, IEventBus? events)
    {
        if (mission.TrainTimer >= 0) return;
        mission.TrainPresent = true;
        mission.TrainTimer = waitSeconds;
        mission.TrainWaitSeconds = waitSeconds;
        mission.TrainNextSeconds = nextSeconds;
        events?.Publish(new TrainArrived(tick));
    }

    /// <summary>Departure clock: a missed train leaves and another arrives later — time is the only cost.</summary>
    private static void UpdateTrain(WorldContext ctx, MissionState mission)
    {
        if (mission.TrainTimer < 0) return;
        mission.TrainTimer -= ctx.Dt;
        if (mission.TrainTimer > 0) return;
        if (mission.TrainPresent)
        {
            mission.TrainPresent = false;
            mission.TrainTimer = mission.TrainNextSeconds;
            mission.TrainsMissed++;
            ctx.Events.Publish(new TrainDeparted(ctx.Tick));
        }
        else
        {
            mission.TrainPresent = true;
            mission.TrainTimer = mission.TrainWaitSeconds;
            ctx.Events.Publish(new TrainArrived(ctx.Tick));
        }
    }

    private static void CompleteStep(WorldContext ctx, MissionState mission)
    {
        var step = ctx.CurrentStep;
        if (step.Objective.Type == CatchTrainObjective.TypeId) mission.TrainTimer = -1; // caught it: the train stays
        ctx.RecordWorld(ActionTypes.MissionStep, properties: new Dictionary<string, string> { ["step"] = step.Id });
        ctx.Events.Publish(new MissionStepCompleted(ctx.Tick, mission.StepIndex, step.Id));
        mission.StepIndex++;
        if (mission.StepIndex >= ctx.Config.Mission.Steps.Count)
        {
            mission.StepIndex = ctx.Config.Mission.Steps.Count - 1;
            mission.Completed = true;
            mission.CompletedTick = ctx.Tick;
            ctx.RecordWorld(ActionTypes.MissionComplete, properties: new Dictionary<string, string> { ["mission"] = ctx.Config.Mission.Id });
            ctx.Events.Publish(new MissionCompleted(ctx.Tick, ctx.Config.Mission.Id));
            if (ctx.IsDeepestLayer) ctx.Events.Publish(new DreamWon(ctx.Tick));
            return;
        }

        var next = ctx.CurrentStep;
        StartStep(ctx.Config, next, ctx.State, ctx.Objectives, ctx.Tick, ctx.Events);
        ctx.Events.Publish(new MissionStepStarted(ctx.Tick, mission.StepIndex, next.Id, next.Text));
    }
}
