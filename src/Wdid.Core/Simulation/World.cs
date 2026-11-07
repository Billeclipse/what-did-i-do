using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Map;
using Wdid.Core.MiniGames;
using Wdid.Core.Missions;
using Wdid.Core.Randomness;
using Wdid.Core.State;
using Wdid.Core.Systems;

namespace Wdid.Core.Simulation;

/// <summary>
/// The simulation facade: owns the state, runs the systems in their fixed order once per <see cref="Tick"/>,
/// takes commands in and publishes events out. Engine-agnostic and fully deterministic.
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
        Config = config;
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

    public GameConfig Config { get; }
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

    /// <summary>Creates a fresh run of the configured level.</summary>
    public static World CreateNew(GameConfig config, ulong seed, IEventBus? events = null, ObjectiveRegistry? objectives = null)
    {
        objectives ??= ObjectiveRegistry.CreateDefault();
        return new World(config, WorldStateFactory.Create(config, seed, objectives), new SplitMix64Random(seed), events ?? new EventBus(),
            objectives: objectives);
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
        foreach (var system in _systems) system.Update(Context);
        State.Tick++;
        State.RngState = _random.State;
    }

    /// <summary>Runs <paramref name="ticks"/> steps.</summary>
    public void Run(int ticks)
    {
        for (var i = 0; i < ticks; i++) Tick();
    }
}
