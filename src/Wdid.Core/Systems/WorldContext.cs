using System.Globalization;
using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Judging;
using Wdid.Core.Layers;
using Wdid.Core.Map;
using Wdid.Core.Missions;
using Wdid.Core.Randomness;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Judgment;

namespace Wdid.Core.Systems;

/// <summary>
/// Everything a system may touch during a tick: static config and map services, the mutable state,
/// the injected RNG and event bus, this tick's commands and the per-tick scratch frame.
/// </summary>
public sealed class WorldContext
{
    public WorldContext(GameConfig config, WorldMap map, WorldState state, IRandom random, IEventBus events, ObjectiveRegistry objectives)
    {
        Objectives = objectives;
        Config = config;
        Map = map;
        State = state;
        Random = random;
        Events = events;
        Sight = new LineOfSight(map);
        Paths = new GridPathfinder(map);
        Lookup = new LevelLookup(config.Level);
        Judge = DreamJudge.Create(config.Norms);
    }

    /// <summary>The config of the current layer (see <see cref="LayerComposer"/>).</summary>
    public GameConfig Config { get; private set; }
    public BalanceConfig Balance => Config.Balance;
    public WorldMap Map { get; }
    public LineOfSight Sight { get; }
    public GridPathfinder Paths { get; }
    public LevelLookup Lookup { get; private set; }
    public WorldState State { get; }
    public IRandom Random { get; }
    public IEventBus Events { get; }

    /// <summary>Mission objective implementations by type.</summary>
    public ObjectiveRegistry Objectives { get; }

    /// <summary>The dream's judge: norms as judgment rules.</summary>
    public Judge<DreamContext> Judge { get; private set; }

    /// <summary>Seconds per tick.</summary>
    public float Dt => Balance.Simulation.TickSeconds;
    public long Tick => State.Tick;
    public ActionLog Log => State.Log;
    public IReadOnlyList<ICommand> Commands { get; internal set; } = Array.Empty<ICommand>();
    public TickFrame Frame { get; } = new();

    /// <summary>Whether systems publish diagnostic events (see <c>World.Diagnostics</c>).</summary>
    public bool Diagnostics { get; set; }

    /// <summary>Number of ticks per continuous-behaviour sample.</summary>
    public int SampleTicks => Math.Max(1, (int)MathF.Round(Balance.Actions.SampleSeconds / Dt));

    /// <summary>The current layer's entry in <c>layers.json</c>, or null for data without layers.</summary>
    public LayerConfig? Layer => LayerComposer.Layer(Config, State.Layer.Number);

    /// <summary>True in the last layer (always, for data without layers): finishing the mission here wins the dream.</summary>
    public bool IsDeepestLayer => State.Layer.Number >= LayerComposer.Count(Config);

    /// <summary>
    /// Switches to another layer's config (same map; other balance, norm weights and Projections). Only the world calls
    /// this, between ticks.
    /// </summary>
    internal void Rebind(GameConfig config)
    {
        Config = config;
        Lookup = new LevelLookup(config.Level);
        Judge = DreamJudge.Create(config.Norms);
    }

    /// <summary>The role with this id, or null (no id, no roles in the data, or unknown).</summary>
    public RoleConfig? RoleOf(string? id) => id is null ? null : Config.Roles?.Roles.FirstOrDefault(r => r.Id == id);

    /// <summary>The mission step currently in progress (the last one once the mission is complete).</summary>
    public MissionStepConfig CurrentStep =>
        Config.Mission.Steps[Math.Min(State.Mission.StepIndex, Config.Mission.Steps.Count - 1)];

    /// <summary>
    /// Records a player action in the log, publishes <see cref="ActionPerformed"/> and makes sure it is judged this tick
    /// (queued for the norm pass, or judged and perceived immediately if those passes already ran).
    /// </summary>
    public ActionRecord RecordPlayerAction(string actionType, IEnumerable<string>? tags = null,
        IReadOnlyDictionary<string, string>? properties = null)
    {
        var p = State.Player;
        var props = new Dictionary<string, string>(properties ?? new Dictionary<string, string>())
        {
            ["step"] = CurrentStep.Id,
        };
        if (p.RoleId is { } role) props["role"] = role; // the context it is judged in (and re-judged in, after the fact)
        var record = ActionRecord.Create(Tick, ActorIds.Player, actionType, p.ZoneId,
            new ActionPosition(p.Position.X, p.Position.Y), tags, props);
        Log.Append(record);
        Events.Publish(new ActionPerformed(Tick, record));
        if (!Frame.NormsEvaluated)
        {
            Frame.NewActions.Add(record); // judged by the norm pass later this tick
            return record;
        }

        // Recorded after the norm pass: judge now (and let NPCs perceive it now if that pass is over too),
        // while the player is still where the action happened.
        foreach (var anomaly in NormEvaluationSystem.Judge(this, record))
            if (Frame.AnomaliesPerceived) SuspicionSystem.Perceive(this, anomaly);
        return record;
    }

    /// <summary>Records a world/system event in the log (for summaries); not judged.</summary>
    public ActionRecord RecordWorld(string actionType, string actorId = ActorIds.World,
        IReadOnlyDictionary<string, string>? properties = null, IEnumerable<string>? tags = null)
    {
        var record = ActionRecord.Create(Tick, actorId, actionType, State.Player.ZoneId,
            new ActionPosition(State.Player.Position.X, State.Player.Position.Y), tags, properties);
        Log.Append(record);
        return record;
    }

    /// <summary>Invariant number formatting for action properties.</summary>
    public static string Num(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    /// <summary>The NPC state with this id.</summary>
    public NpcState Npc(string id) => State.Npcs.First(n => n.Id == id);
}
