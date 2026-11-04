using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Simulation;

namespace Wdid.Core.Tests.Support;

/// <summary>Builds worlds for tests: the real default data, or a tiny custom map that reuses the default balance and norms.</summary>
public static class TestWorlds
{
    private static readonly Lazy<GameConfig> Default = new(GameDataLoader.LoadDefault);

    public static GameConfig DefaultConfig => Default.Value;

    /// <summary>
    /// Tiny level from ASCII rows. Legend: '#' wall, '.' floor (zone "room"), 'k' floor (zone "kitchen", restricted),
    /// 'T' table, '=' barrier, 'w' water. NPCs and spots are supplied by the caller.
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
            Mission = mission ?? SingleStepMission(),
            Level = level,
        };
        var errors = ConfigValidator.Validate(config);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
        return config;
    }

    /// <summary>A mission with one step that never completes (interact with a non-existent target is not allowed, so use hold_item).</summary>
    public static MissionConfig SingleStepMission(IReadOnlyDictionary<string, double>? weights = null) => new()
    {
        Id = "test", Name = "Test",
        Steps = new[]
        {
            new MissionStepConfig
            {
                Id = "test_step", Text = "Test",
                Objective = new ObjectiveConfig { Type = "hold_item", Item = "nothing" },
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
        return (World.CreateNew(config, seed, bus), events);
    }
}
