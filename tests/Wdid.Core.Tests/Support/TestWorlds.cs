using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Missions;
using Wdid.Core.Simulation;

namespace Wdid.Core.Tests.Support;

/// <summary>Builds worlds for tests: the real default data, or a tiny custom map that reuses the default balance and norms.</summary>
public static class TestWorlds
{
    /// <summary>
    /// Today's data without the P1 pressure rules, for replaying keys pressed before them: with limited breath the same
    /// keys are another walk, and what those runs measure is the suspicion balance.
    /// </summary>
    public static GameConfig WithoutPressure(GameConfig config) => config with
    {
        Balance = config.Balance with { Pressure = new PressureConfig(), Npc = config.Balance.Npc with { ChaseSpeed = 4.4f } },
        Layers = config.Layers! with { Layers = config.Layers.Layers.Select((l, i) => i == 0 ? l with { CollapsesToKick = 0 } : l).ToList() },
    };

    /// <summary>Forces a collapse on the next tick, after letting the blackout of an earlier one pass.</summary>
    public static void Collapse(World world)
    {
        while (world.State.Dream.BlackoutRemaining > 0) world.Tick();
        foreach (var n in world.State.Npcs) n.Suspicion = 1f;
        world.State.Dream.AttackPressure = 100;
        world.Tick();
    }

    private static readonly Lazy<GameConfig> Default = new(GameDataLoader.LoadDefault);

    public static GameConfig DefaultConfig => Default.Value;

    /// <summary>
    /// Tiny level from ASCII rows. Legend: '#' wall, '.' floor (zone "room"), 'k' floor (zone "kitchen", restricted),
    /// 'T' table, '=' barrier, 'w' water, 'g' ticket gate. NPCs and spots are supplied by the caller.
    /// </summary>
    public static GameConfig Custom(string[] rows, int startX, int startY,
        IReadOnlyList<NpcConfig>? npcs = null, IReadOnlyList<HidingSpotConfig>? spots = null,
        IReadOnlyList<ItemConfig>? items = null, IReadOnlyList<PropConfig>? props = null,
        MissionConfig? mission = null, Func<BalanceConfig, BalanceConfig>? balance = null)
    {
        var baseLevel = DefaultConfig.Level;
        var level = new LevelConfig
        {
            Id = "test", Name = "Test",
            TileKinds = baseLevel.TileKinds,
            Legend = new Dictionary<string, LegendEntryConfig>
            {
                ["#"] = new() { Kind = "wall" },
                ["."] = new() { Kind = "floor", Zone = "room" },
                ["k"] = new() { Kind = "floor", Zone = "kitchen" },
                ["T"] = new() { Kind = "furniture", Zone = "room" },
                ["="] = new() { Kind = "barrier", Zone = "room" },
                ["w"] = new() { Kind = "water", Zone = "room" },
                ["g"] = new() { Kind = "gate", Zone = "room" },
            },
            Rows = rows,
            Zones = new[]
            {
                new ZoneConfig { Id = "room", Name = "a quiet room", Tags = new[] { "indoor", "calm" } },
                new ZoneConfig { Id = "kitchen", Name = "the kitchen", Tags = new[] { "indoor", "restricted" } },
            },
            PlayerStartX = startX, PlayerStartY = startY,
            Npcs = npcs ?? Array.Empty<NpcConfig>(),
            HidingSpots = spots ?? Array.Empty<HidingSpotConfig>(),
            Items = items ?? Array.Empty<ItemConfig>(),
            Props = props ?? Array.Empty<PropConfig>(),
        };
        var config = new GameConfig
        {
            Balance = balance is null ? DefaultConfig.Balance : balance(DefaultConfig.Balance),
            Norms = DefaultConfig.Norms,
            Mission = mission ?? SingleStepMission(startX, startY),
            Level = level,
        };
        var errors = ConfigValidator.Validate(config, Objectives);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
        return config;
    }

    /// <summary>The default objectives plus the test-only <see cref="NeverObjective"/>.</summary>
    public static ObjectiveRegistry Objectives { get; } = CreateObjectives();

    private static ObjectiveRegistry CreateObjectives()
    {
        var registry = ObjectiveRegistry.CreateDefault();
        registry.Register(new NeverObjective());
        return registry;
    }

    /// <summary>A mission with one step that never completes (so tests can run any length on a small map).</summary>
    public static MissionConfig SingleStepMission(int checkpointX, int checkpointY, IReadOnlyDictionary<string, double>? weights = null) => new()
    {
        Id = "test", Name = "Test",
        Steps = new[]
        {
            new MissionStepConfig
            {
                Id = "test_step", Text = "Test",
                Objective = new ObjectiveConfig { Type = NeverObjective.TypeId },
                CheckpointX = checkpointX, CheckpointY = checkpointY,
                NormWeights = weights ?? new Dictionary<string, double>(),
            },
        },
    };

    public static NpcConfig Npc(string id, int x, int y, float alertness = 1f, bool staff = false, float wait = 1000,
        params (int X, int Y)[] extraStops)
    {
        var routine = new List<RoutineStepConfig> { new() { X = x, Y = y, Wait = wait, Activity = "stand" } };
        routine.AddRange(extraStops.Select(s => new RoutineStepConfig { X = s.X, Y = s.Y, Wait = wait, Activity = "stand" }));
        return new NpcConfig { Id = id, Name = id, X = x, Y = y, Alertness = alertness, WalkSpeed = 2f, Staff = staff, Routine = routine };
    }

    /// <summary>Creates a world and collects every published event.</summary>
    public static (World World, List<IWorldEvent> Events) Create(GameConfig config, ulong seed = 1)
    {
        var bus = new EventBus();
        var events = new List<IWorldEvent>();
        bus.Subscribe(events.Add);
        return (World.CreateNew(config, seed, bus, Objectives), events);
    }
}
