using Wdid.Core.Config;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Summary;
using Wdid.Judgment;

namespace Wdid.Core.Layers;

/// <summary>
/// Reads a run stay by stay: every finished stay in a layer plus the current one, each summarised from its own window of
/// the action log with the config that layer was played with. Built on demand (it allocates); never per frame.
/// </summary>
public static class LayerReport
{
    /// <summary>All stays of the run so far, oldest first; the last entry is the current one.</summary>
    public static IReadOnlyList<LayerStay> Stays(World world)
    {
        var state = world.State;
        var stays = new List<LayerStay>();
        foreach (var visit in state.Layer.History)
            stays.Add(Stay(world.LoadedConfig, state.Log, visit.Layer, visit.FromTick, visit.ToTick,
                visit.KickedOut ? LayerOutcome.KickedOut : LayerOutcome.Completed));
        stays.Add(Current(world));
        return stays;
    }

    /// <summary>The stay being played right now.</summary>
    public static LayerStay Current(World world)
    {
        var state = world.State;
        return Stay(world.LoadedConfig, state.Log, state.Layer.Number, state.Layer.StartTick, state.Tick,
            state.Mission.Completed ? LayerOutcome.Completed : LayerOutcome.InProgress);
    }

    private static LayerStay Stay(GameConfig loaded, ActionLog log, int layer, long fromTick, long toTick, LayerOutcome outcome)
    {
        var config = LayerComposer.Compose(loaded, layer);
        var tickSeconds = config.Balance.Simulation.TickSeconds;
        var summary = LevelSummaryBuilder.Build(config, log, fromTick, toTick);
        var firstHostile = log.Query(new ActionQuery { FromTick = fromTick, ToTick = toTick, ActionType = ActionTypes.HostileEpisode }).FirstOrDefault();
        var seconds = outcome == LayerOutcome.Completed ? summary.MissionSeconds : (toTick - fromTick) * (double)tickSeconds;
        return new LayerStay(layer, LayerComposer.Layer(loaded, layer)?.Name ?? config.Level.Name, fromTick, toTick, outcome, seconds,
            firstHostile is null ? null : (firstHostile.Tick - fromTick) * (double)tickSeconds, summary);
    }
}
