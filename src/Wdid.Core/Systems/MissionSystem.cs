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
        mission.StepSeconds += ctx.Dt;
        var step = ctx.CurrentStep;
        ctx.Objectives.Get(step.Objective.Type).Tick(ctx, step.Objective);

        // Several steps may complete in one tick (e.g. the briefcase was already taken before it was asked for).
        var guard = ctx.Config.Mission.Steps.Count;
        while (!mission.Completed && guard-- > 0 && ctx.Objectives.Get(ctx.CurrentStep.Objective.Type).IsMet(ctx, ctx.CurrentStep.Objective))
            CompleteStep(ctx, mission);
    }

    /// <summary>Initialises step 0 for a fresh run.</summary>
    public static void Begin(GameConfig config, WorldState state, ObjectiveRegistry objectives)
    {
        state.Mission.StepIndex = 0;
        StartStep(config.Mission.Steps[0], state, objectives, 0, null);
    }

    /// <summary>Where the player respawns if the dream collapses during <paramref name="step"/>.</summary>
    public static Vec2 CheckpointOf(MissionStepConfig step) => new GridPos(step.CheckpointX, step.CheckpointY).Center;

    private static void StartStep(MissionStepConfig step, WorldState state, ObjectiveRegistry objectives, long tick, IEventBus? events)
    {
        var mission = state.Mission;
        mission.StepSeconds = 0;
        mission.Checkpoint = CheckpointOf(step);
        mission.CheckpointInventory = state.Player.Inventory.ToList();
        mission.TrainTimer = -1; // no schedule unless the objective starts one (a train already there stays)
        objectives.Get(step.Objective.Type).OnStart(step.Objective, mission, tick, events);
    }

    private static void CompleteStep(WorldContext ctx, MissionState mission)
    {
        var step = ctx.CurrentStep;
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
            return;
        }

        var next = ctx.CurrentStep;
        StartStep(next, ctx.State, ctx.Objectives, ctx.Tick, ctx.Events);
        ctx.Events.Publish(new MissionStepStarted(ctx.Tick, mission.StepIndex, next.Id, next.Text));
    }
}
