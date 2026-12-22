using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Judging;
using Wdid.Core.Layers;
using Wdid.Core.Map;
using Wdid.Core.MiniGames;
using Wdid.Core.Missions;
using Wdid.Core.Randomness;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Core.Simulation;

/// <summary>
/// The simulation facade: owns the state, runs the systems in their fixed order once per <see cref="Tick"/>,
/// takes commands in and publishes events out. Engine-agnostic and fully deterministic. It also moves the run between
/// the dream's layers — between ticks, never inside the system pipeline, because a layer change swaps the config the
/// systems read.
/// </summary>
public sealed class World
{
    private readonly List<ICommand> _pending = new();
    private readonly List<IWorldEvent> _tickEvents = new();
    private readonly IRandom _random;
    private readonly IReadOnlyList<IWorldSystem> _systems;

    /// <summary>Wraps an existing state (new or loaded). The RNG continues from <see cref="WorldState.RngState"/>.</summary>
    public World(GameConfig config, WorldState state, IRandom random, IEventBus events, MiniGameRegistry? registry = null,
        ObjectiveRegistry? objectives = null)
    {
        LoadedConfig = config.ComposedFrom ?? config;
        Config = LayerComposer.Compose(LoadedConfig, state.Layer.Number, state.Layer.Carry);
        config = Config;
        State = state;
        Events = events;
        _random = random;
        _random.Restore(state.RngState);
        Map = new WorldMap(config.Level);
        Context = new WorldContext(config, Map, state, random, events, objectives ?? ObjectiveRegistry.CreateDefault());
        MiniGames = new MiniGameSystem(registry ?? MiniGameRegistry.CreateDefault(config.Balance.MiniGames));
        _systems = DefaultSystems(MiniGames);
        events.Subscribe(_tickEvents.Add);
    }

    /// <summary>The config of the current layer: what the systems and the views read. Changes when the layer does.</summary>
    public GameConfig Config { get; private set; }

    /// <summary>The data as loaded, with every layer in it.</summary>
    public GameConfig LoadedConfig { get; }
    public WorldState State { get; }
    public WorldMap Map { get; }
    public IEventBus Events { get; }

    /// <summary>Read-only access to services (line of sight, lookups) for adapters and tests.</summary>
    public WorldContext Context { get; }

    /// <summary>The mini-game runner (and its registry).</summary>
    public MiniGameSystem MiniGames { get; }

    /// <summary>The mini-game being played right now (a fresh view rebuilt from state), or null.</summary>
    public IMiniGame? ActiveMiniGame => MiniGames.Restore(State.MiniGames);

    /// <summary>Events published during the most recent tick.</summary>
    public IReadOnlyList<IWorldEvent> LastTickEvents => _tickEvents;

    /// <summary>Seconds per tick.</summary>
    public float TickSeconds => Config.Balance.Simulation.TickSeconds;

    /// <summary>Simulation time in seconds.</summary>
    public double TimeSeconds => State.TimeSeconds(TickSeconds);

    /// <summary>Number of layers the dream has (1 for data without layers).</summary>
    public int LayerCount => LayerComposer.Count(LoadedConfig);

    /// <summary>True once the mission is finished in a layer that has another one below it: a <see cref="DescendCommand"/> goes deeper.</summary>
    public bool CanDescend => State.Mission.Completed && State.Layer.Number < LayerCount;

    /// <summary>True once the mission is finished in the deepest layer.</summary>
    public bool DreamWon => State.Mission.Completed && Context.IsDeepestLayer;

    /// <summary>
    /// The tiles where the current step can be completed (empty = unknown), for views that point the way. Walks the whole
    /// map: ask once per step.
    /// </summary>
    public IReadOnlyList<GridPos> GoalTiles()
    {
        var objective = Context.CurrentStep.Objective;
        return Context.Objectives.Get(objective.Type).GoalTiles(objective, ObjectiveValidation.Create(Config)).ToList();
    }

    /// <summary>
    /// Creates a fresh run of the configured level, in the first layer unless <paramref name="startLayer"/> (1-based) says
    /// otherwise; <paramref name="startCarry"/> starts that layer as if the one above had ended with this verdict tier
    /// (tools and tests: what does a clean or a bad history do to this layer?).
    /// </summary>
    public static World CreateNew(GameConfig config, ulong seed, IEventBus? events = null, ObjectiveRegistry? objectives = null,
        int startLayer = 1, string? startCarry = null)
    {
        objectives ??= ObjectiveRegistry.CreateDefault();
        return new World(config, WorldStateFactory.Create(config, seed, objectives, startLayer, startCarry), new SplitMix64Random(seed),
            events ?? new EventBus(), objectives: objectives);
    }

    /// <summary>The system pipeline, in the order defined by the plan (§3.2).</summary>
    public static IReadOnlyList<IWorldSystem> DefaultSystems(MiniGameSystem miniGames) => new IWorldSystem[]
    {
        new InputSystem(),
        new MovementSystem(),
        new PerceptionSystem(),
        new NormEvaluationSystem(),
        new SuspicionSystem(),
        new NpcBehaviourSystem(),
        new TensionSystem(),
        new HidingSystem(),
        miniGames,
        new MissionSystem(),
    };

    /// <summary>Records every command (with its tick) when set; attach before the first tick to capture a whole run.</summary>
    public Recording.CommandRecorder? Recorder { get; set; }

    /// <summary>
    /// Publishes extra diagnostic events (e.g. <see cref="Events.GossipSpread"/>) for tuning tools. Off in the game, where
    /// they would only allocate.
    /// </summary>
    public bool Diagnostics
    {
        get => Context.Diagnostics;
        set => Context.Diagnostics = value;
    }

    /// <summary>Commands queued for the next tick (a host that rests after the mission still has to run that tick).</summary>
    public int PendingCommands => _pending.Count;

    /// <summary>Queues a command for the next tick.</summary>
    public void Enqueue(ICommand command)
    {
        Recorder?.Record(State.Tick, command);
        _pending.Add(command);
    }

    /// <summary>Advances the simulation by exactly one fixed step.</summary>
    public void Tick()
    {
        _tickEvents.Clear();
        Context.Frame.Clear();
        Context.Commands = _pending.ToArray();
        _pending.Clear();
        ChangeLayerIfDue();
        if (State.Dream.BlackoutRemaining > 0)
        {
            _systems[0].Update(Context); // only the input stage: keys pressed or let go in the dark still count
            State.Dream.BlackoutRemaining = HintDismissed() ? 0 : MathF.Max(0, State.Dream.BlackoutRemaining - TickSeconds);
            if (State.Dream.BlackoutRemaining <= 0) State.Dream.Hint = State.Dream.LossReason = null;
        }
        else
        {
            foreach (var system in _systems) system.Update(Context);
        }

        State.Tick++;
        State.RngState = _random.State;
    }

    /// <summary>A key pressed (not let go) ends a blackout that only goes on for its hint, once it has lasted as long as a silent one.</summary>
    private bool HintDismissed()
    {
        if (State.Dream.Hint is null || LoadedConfig.Hints is not { } hints) return false;
        if (hints.Seconds - State.Dream.BlackoutRemaining < Config.Balance.Pressure.BlackoutSeconds) return false;
        if (hints.OnlyActKeysClose) return Context.Commands.Any(c => c is InteractCommand or JumpCommand);
        return Context.Commands.Any(c => c is not (MoveCommand { Direction.IsZero: true } or RunCommand { Running: false }));
    }

    /// <summary>
    /// Layer changes happen at the start of a tick, so the tick then runs entirely in the new layer: up when the last
    /// collapse threw the player out (from the first layer: the same layer again), down when a <see cref="DescendCommand"/> arrives after a finished mission.
    /// </summary>
    private void ChangeLayerIfDue()
    {
        var layer = State.Layer;
        if (layer.KickPending)
        {
            layer.KickPending = false;
            if (!State.Mission.Completed)
            {
                EnterLayer(Math.Max(1, layer.Number - 1), kickedOut: true);
                return;
            }
        }

        if (!CanDescend) return;
        var commands = Context.Commands;
        for (var i = 0; i < commands.Count; i++)
        {
            if (commands[i] is not DescendCommand) continue;
            EnterLayer(layer.Number + 1, kickedOut: false);
            return;
        }
    }

    private void EnterLayer(int number, bool kickedOut)
    {
        var from = State.Layer.Number;
        var seed = LayerTransition.SeedFor(_random.State, number);

        // The stay that ends is judged from its part of the log; going down, that verdict shapes the next layer.
        // Thrown out, nothing carries: the layer above has forgotten the player.
        var verdict = DreamVerdict.ForWindow(Config, State.Log, State.Layer.StartTick, State.Tick - 1);
        var carry = kickedOut ? null : verdict?.Tier.Id;
        Config = LayerComposer.Compose(LoadedConfig, number, carry);
        Context.Rebind(Config);
        LayerTransition.Enter(State, Config, Context.Objectives, number, kickedOut, seed, verdict, carry);
        _random.Restore(seed);
        Context.RecordWorld(ActionTypes.LayerStart, properties: new Dictionary<string, string>
        {
            ["layer"] = number.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["kickedOut"] = kickedOut ? "true" : "false",
        });
        Events.Publish(new LayerChanged(State.Tick, from, number, kickedOut));
        var step = Context.CurrentStep;
        Events.Publish(new MissionStepStarted(State.Tick, 0, step.Id, step.Text));
    }

    /// <summary>Runs <paramref name="ticks"/> steps.</summary>
    public void Run(int ticks)
    {
        for (var i = 0; i < ticks; i++) Tick();
    }
}
