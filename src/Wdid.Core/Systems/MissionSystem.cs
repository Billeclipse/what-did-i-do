using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Simulation;
using Wdid.Core.State;

namespace Wdid.Core.Systems;

/// <summary>
/// Advances the mission: checks the current step's objective, moves to the next step (which changes what is
/// "normal"), keeps the respawn checkpoint and runs the train schedule for the catch-the-train step.
/// </summary>
public sealed class MissionSystem : IWorldSystem
{
    public const string ObjectiveInteract = "interact";
    public const string ObjectiveHoldItem = "hold_item";
    public const string ObjectiveReachZone = "reach_zone";
    public const string ObjectiveCatchTrain = "catch_train";
    public const string ObjectiveGiveItem = "give_item";

    /// <inheritdoc />
    public void Update(WorldContext ctx)
    {
        var mission = ctx.State.Mission;
        if (mission.Completed) return;
        mission.StepSeconds += ctx.Dt;
        UpdateTrain(ctx, mission);

        // Several steps may complete in one tick (e.g. the briefcase was already taken before it was asked for).
        var guard = ctx.Config.Mission.Steps.Count;
        while (!mission.Completed && guard-- > 0 && IsObjectiveMet(ctx, ctx.CurrentStep))
            CompleteStep(ctx, mission);
    }

    /// <summary>Initialises step 0 for a fresh run.</summary>
    public static void Begin(GameConfig config, WorldState state)
    {
        state.Mission.StepIndex = 0;
        state.Mission.Checkpoint = state.Player.Position;
        state.Mission.CheckpointInventory = state.Player.Inventory.ToList();
        ConfigureTrainForStep(config.Mission.Steps[0], state.Mission);
    }

    private static bool IsObjectiveMet(WorldContext ctx, MissionStepConfig step)
    {
        var o = step.Objective;
        var p = ctx.State.Player;
        return o.Type switch
        {
            ObjectiveInteract => ctx.Frame.Interactions.Contains(o.Target!),
            ObjectiveHoldItem => p.Inventory.Contains(o.Item!),
            ObjectiveReachZone => p.ZoneId == o.Zone && (o.Item is null || p.Inventory.Contains(o.Item)),
            ObjectiveCatchTrain => ctx.State.Mission.TrainPresent && p.ZoneId == o.Zone,
            ObjectiveGiveItem => TryGive(ctx, o),
            _ => false,
        };
    }

    private static bool TryGive(WorldContext ctx, ObjectiveConfig o)
    {
        var p = ctx.State.Player;
        if (!ctx.Frame.Interactions.Contains(o.Target!) || !p.Inventory.Contains(o.Item!)) return false;
        p.Inventory.Remove(o.Item!);
        var item = ctx.State.Items.FirstOrDefault(i => i.Id == o.Item);
        if (item is not null)
        {
            item.CarriedBy = o.Target;
            item.Delivered = true;
        }

        ctx.RecordPlayerAction(ActionTypes.GiveItem, properties: new Dictionary<string, string>
        {
            ["target"] = o.Target!, ["targetName"] = ctx.Lookup.NameOf(o.Target!), ["item"] = o.Item!,
        });
        return true;
    }

    private static void CompleteStep(WorldContext ctx, MissionState mission)
    {
        var step = ctx.CurrentStep;
        ctx.RecordWorld(ActionTypes.MissionStep, properties: new Dictionary<string, string> { ["step"] = step.Id });
        ctx.Events.Publish(new MissionStepCompleted(ctx.Tick, mission.StepIndex, step.Id));
        mission.StepIndex++;
        mission.StepSeconds = 0;
        if (mission.StepIndex >= ctx.Config.Mission.Steps.Count)
        {
            mission.StepIndex = ctx.Config.Mission.Steps.Count - 1;
            mission.Completed = true;
            mission.CompletedTick = ctx.Tick;
            ctx.RecordWorld(ActionTypes.MissionComplete, properties: new Dictionary<string, string> { ["mission"] = ctx.Config.Mission.Id });
            ctx.Events.Publish(new MissionCompleted(ctx.Tick, ctx.Config.Mission.Id));
            return;
        }

        mission.Checkpoint = ctx.State.Player.Position;
        mission.CheckpointInventory = ctx.State.Player.Inventory.ToList();
        var next = ctx.CurrentStep;
        ConfigureTrainForStep(next, mission);
        if (next.Objective.Type == ObjectiveCatchTrain) ctx.Events.Publish(new TrainArrived(ctx.Tick));
        ctx.Events.Publish(new MissionStepStarted(ctx.Tick, mission.StepIndex, next.Id, next.Text));
    }

    private static void ConfigureTrainForStep(MissionStepConfig step, MissionState mission)
    {
        if (step.Objective.Type == ObjectiveCatchTrain)
        {
            mission.TrainPresent = true;
            mission.TrainTimer = step.Objective.TrainWaitSeconds;
        }
        else
        {
            // Before the train step there is no train; after it, the train (with the contact) stays.
            mission.TrainTimer = -1;
        }
    }

    private static void UpdateTrain(WorldContext ctx, MissionState mission)
    {
        var objective = ctx.CurrentStep.Objective;
        if (objective.Type != ObjectiveCatchTrain || mission.TrainTimer < 0) return;
        mission.TrainTimer -= ctx.Dt;
        if (mission.TrainTimer > 0) return;
        if (mission.TrainPresent)
        {
            mission.TrainPresent = false;
            mission.TrainTimer = objective.NextTrainSeconds;
            mission.TrainsMissed++;
            ctx.Events.Publish(new TrainDeparted(ctx.Tick));
        }
        else
        {
            mission.TrainPresent = true;
            mission.TrainTimer = objective.TrainWaitSeconds;
            ctx.Events.Publish(new TrainArrived(ctx.Tick));
        }
    }
}
