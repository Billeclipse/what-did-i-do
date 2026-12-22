using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Simulation;

namespace Wdid.Core.Tests.Support;

/// <summary>
/// A small room with a kitchen next to it and one role, the cook: its uniform hangs in the locker (2,4), the player's start,
/// and the kitchen is its only home zone. A bush (7,2) is a hiding spot without a uniform.
/// </summary>
public static class RoleWorlds
{
    public static readonly string[] Rows =
    {
        "##########",
        "#........#",
        "#........#",
        "#........#",
        "#........#",
        "#....kkkk#",
        "#....kkkk#",
        "##########",
    };

    public const int LockerX = 2, LockerY = 4;

    public static RoleConfig Cook { get; } = new()
    {
        Id = "cook", Name = "Cook",
        HomeZones = new[] { "kitchen" },
        UniformSpots = new[] { "locker" },
        Overrides = new[]
        {
            new RoleNormOverrideConfig { Norm = "private", Action = ActionTypes.EnterZone, RequiredTags = new[] { "restricted" }, Score = 0 },
            new RoleNormOverrideConfig { Norm = "private", Action = ActionTypes.InZone, RequiredTags = new[] { "restricted" }, Score = 0 },
        },
    };

    public static RolesConfig Roles { get; } = new() { ChangeSeconds = 1.5f, KnownDisguiseGainMultiplier = 2f, Roles = new[] { Cook } };

    public static GameConfig Config(params NpcConfig[] npcs)
    {
        var spots = new[]
        {
            new HidingSpotConfig { Id = "locker", Kind = "locker", X = LockerX, Y = LockerY, HideAnomaly = 0 },
            new HidingSpotConfig { Id = "bush", Kind = "bush", X = 7, Y = 2, HideAnomaly = 0 },
        };
        var config = TestWorlds.Custom(Rows, LockerX, LockerY, npcs: npcs, spots: spots) with { Roles = Roles };
        var errors = ConfigValidator.Validate(config, TestWorlds.Objectives);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
        return config;
    }

    /// <summary>An NPC standing still at (x, y), looking in direction (faceX, faceY).</summary>
    public static NpcConfig Watcher(string id, int x, int y, float faceX, float faceY, float alertness = 1f) =>
        TestWorlds.Npc(id, x, y, alertness) with
        {
            Routine = new[] { new RoutineStepConfig { X = x, Y = y, Wait = 100000, Activity = "stand", FaceX = faceX, FaceY = faceY } },
        };

    /// <summary>
    /// Duties for the cook: a request comes the first tick an eligible diner sees the player (chance far above 1 per tick),
    /// <paramref name="seconds"/> to serve it; <paramref name="realStaff"/> are the kitchen's real cooks.
    /// </summary>
    public static GameConfig WithDuties(GameConfig config, float seconds = 8f, float cooldown = 20f, float staffMultiplier = 1.5f,
        string[]? requesters = null, string[]? realStaff = null)
    {
        var duty = new DutyConfig
        {
            Seconds = seconds, CooldownSeconds = cooldown, RequestRadius = 4f, RequestChancePerSecond = 1000f,
            ServeRange = 1.2f, ServeSeconds = 1f,
        };
        var cook = Cook with { Requesters = requesters ?? new[] { "diner" }, RealStaff = realStaff ?? Array.Empty<string>() };
        var result = config with { Roles = Roles with { Duty = duty, RealStaffGainMultiplier = staffMultiplier, Roles = new[] { cook } } };
        var errors = ConfigValidator.Validate(result, TestWorlds.Objectives);
        if (errors.Count > 0) throw new InvalidOperationException(string.Join("\n", errors));
        return result;
    }

    /// <summary>Puts the uniform on at the locker and walks to (x, y); <paramref name="events"/> keeps what happened on the way.</summary>
    public static void CookAt(World world, List<IWorldEvent> events, int x, int y)
    {
        PutOn(world);
        events.Clear();
        world.Enqueue(new HideCommand());
        world.Enqueue(new MoveToCommand(x, y, false));
        for (var i = 0; i < 200 && (world.State.Player.AutoPath is not null || world.State.Player.Hidden || world.State.Player.IsMoving); i++)
            world.Tick();
    }

    /// <summary>Ticks a change takes once requested.</summary>
    public static int ChangeTicks(GameConfig config) =>
        (int)MathF.Round(config.Roles!.ChangeSeconds / config.Balance.Simulation.TickSeconds);

    /// <summary>A world one tick old (NPCs have looked around once), events collected from then on.</summary>
    public static (World World, List<IWorldEvent> Events) Create(GameConfig config)
    {
        var (world, events) = TestWorlds.Create(config);
        world.Tick();
        events.Clear();
        return (world, events);
    }

    /// <summary>Hides at the spot the player stands on and asks to change (two ticks); the change itself is still to run.</summary>
    public static void HideAndAskToChange(World world)
    {
        world.Enqueue(new HideCommand());
        world.Tick();
        world.Enqueue(new ChangeRoleCommand());
        world.Tick();
    }

    /// <summary>Hides, changes and waits until the change is done.</summary>
    public static void PutOn(World world)
    {
        HideAndAskToChange(world);
        world.Run(ChangeTicks(world.Config));
    }
}
