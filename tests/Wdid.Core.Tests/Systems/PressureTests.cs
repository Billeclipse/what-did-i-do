using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Layers;
using Wdid.Core.Recording;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

/// <summary>
/// Milestone P1, pressure: breath is limited, a hostile dream lets no mission step finish, a collapse costs something, and
/// speedrunning therefore no longer beats hiding. The numbers come from playtest 3 (<c>playtests/2026-12-22</c>).
/// </summary>
public sealed class PressureTests
{
    private static readonly GameConfig Config = TestWorlds.DefaultConfig;
    private static readonly PressureConfig Rules = Config.Balance.Pressure;

    private static GameConfig Hall() => TestWorlds.Custom(new[]
    {
        "############################################################",
        "#..........................................................#",
        "############################################################",
    }, 1, 1);

    private static int Ticks(double seconds) => (int)Math.Round(seconds / Config.Balance.Simulation.TickSeconds);

    [Fact]
    public void Sprint_LastsSprintSeconds_ThenWalkingOnly_UntilTheBreathIsBack()
    {
        var (world, _) = TestWorlds.Create(Hall());
        var p = world.State.Player;
        world.Enqueue(new MoveCommand(new Vec2(1, 0)));
        world.Enqueue(new RunCommand(true));

        world.Run(Ticks(Rules.SprintSeconds) - 2);
        p.Running.Should().BeTrue("there is breath left");
        world.Run(4);
        p.Winded.Should().BeTrue();
        p.Running.Should().BeFalse("shift is still held, but the breath is gone");
        p.Velocity.Length.Should().BeApproximately(Config.Balance.Player.WalkSpeed, 0.01f);
        world.Enqueue(new JumpCommand());
        world.Tick();
        p.IsJumping.Should().BeFalse("hopping would outrun a chase");

        world.Run(Ticks(Rules.SprintRecoverSeconds) - 10);
        p.Running.Should().BeFalse("winded means a full recovery");
        world.Run(12);
        p.Running.Should().BeTrue("the key is still held and the breath is back");
    }

    [Fact]
    public void TheBreath_IsOnlySavedOnceItIsUsed()
    {
        var (world, _) = TestWorlds.Create(Hall());
        WorldStateSerializer.Serialize(world.State).Should().NotContain("sprintSpent").And.NotContain("winded");
        world.Enqueue(new MoveCommand(new Vec2(1, 0)));
        world.Enqueue(new RunCommand(true));
        world.Run(20);

        var json = WorldStateSerializer.Serialize(world.State);

        WorldStateSerializer.Deserialize(json).Player.SprintSpent.Should().Be(world.State.Player.SprintSpent).And.BeGreaterThan(0);
    }

    [Fact]
    public void ChaseSpeed_RisesWithTheLayer_AlwaysBetweenWalkingAndRunning()
    {
        var speeds = Enumerable.Range(1, 3).Select(n => LayerComposer.Compose(Config, n).Balance.Npc.ChaseSpeed).ToList();

        speeds.Should().BeInAscendingOrder().And.OnlyHaveUniqueItems();
        speeds.Should().OnlyContain(s => s > Config.Balance.Player.WalkSpeed && s < Config.Balance.Player.RunSpeed);

        var layers = Config.Layers!.Layers.ToList();
        layers[2] = layers[2] with { ChaseSpeed = Config.Balance.Player.RunSpeed };
        ConfigValidator.Validate(Config with { Layers = Config.Layers with { Layers = layers } })
            .Should().Contain(e => e.Contains("chaseSpeed"), "a chase nobody can outrun is not a chase");
    }

    [Fact]
    public void WhileTheDreamIsHostile_NoStepCompletes_AndItCountsOnceItIsCalm()
    {
        var (world, events) = TestWorlds.Create(Config, 7);
        world.State.Mission.StepIndex = 1; // find_briefcase: hold it
        world.State.Dream.IsHostile = true;
        var hunter = world.State.Npcs[0];
        hunter.Mood = NpcMood.Hostile;
        hunter.Suspicion = 1f;
        world.State.Player.Inventory.Add("briefcase");

        world.Tick();
        world.State.Dream.IsHostile.Should().BeTrue();
        events.OfType<MissionStepCompleted>().Should().BeEmpty();

        hunter.Mood = NpcMood.Friendly;
        hunter.Suspicion = 0;
        world.Tick();
        events.OfType<MissionStepCompleted>().Should().Contain(e => e.StepId == "find_briefcase", "what was taken during the chase is not lost");
    }

    [Fact]
    public void ACollapse_BlacksOut_AndPutsEveryoneBackWhereTheStepBegan()
    {
        var (world, _) = TestWorlds.Create(Config with { Hints = null }, 7);
        var start = world.State.Npcs.ToDictionary(n => n.Id, n => n.Position);
        world.Run(Ticks(20));
        world.State.Npcs.Should().Contain(n => Vec2.Distance(n.Position, start[n.Id]) > 1f, "the town moves about");

        TestWorlds.Collapse(world);

        world.State.Npcs.Should().OnlyContain(n => n.Position == start[n.Id]);
        world.State.Dream.BlackoutRemaining.Should().Be(Rules.BlackoutSeconds);
        var before = world.State.Player.Position;
        world.Enqueue(new MoveCommand(new Vec2(1, 0)));
        world.Run(Ticks(Rules.BlackoutSeconds) - 2);
        world.State.Player.Position.Should().Be(before, "nobody acts in the dark");
        world.State.Npcs.Should().OnlyContain(n => n.Position == start[n.Id]);
        world.Run(10);
        world.State.Player.Position.X.Should().BeGreaterThan(before.X, "a key pressed in the dark counts when the light is back");
    }

    public static TheoryData<int, ulong> LayersAndSeeds
    {
        get
        {
            var data = new TheoryData<int, ulong>();
            foreach (var layer in new[] { 1, 2, 3 })
                foreach (var seed in new ulong[] { 1, 2, 3, 4, 5, 7 })
                    data.Add(layer, seed);
            return data;
        }
    }

    private static (World World, List<IWorldEvent> Events) Speedrun(GameConfig config, int layer, ulong seed)
    {
        var bus = new EventBus();
        var events = new List<IWorldEvent>();
        bus.Subscribe(events.Add);
        var world = World.CreateNew(config, seed, bus, startLayer: layer);
        var runner = new ScriptRunner(world, CommandScript.Load(RepoPaths.File("scripts", "speedrun.json")));
        while (!runner.Done) { runner.BeforeTick(); world.Tick(); }
        return (world, events);
    }

    [Theory]
    [MemberData(nameof(LayersAndSeeds))]
    public void Speedrunning_WithoutHiding_FinishesNoLayer(int layer, ulong seed)
    {
        var (world, events) = Speedrun(Config, layer, seed);

        events.OfType<PlayerHidden>().Should().BeEmpty();
        events.OfType<MissionCompleted>().Should().BeEmpty();
        world.State.Layer.History.Should().ContainSingle(v => v.KickedOut, "running into the same wall twice throws you out");
    }

    /// <summary>The control: the same script under the data of playtest 3 wins, so it is the new rules that stop it.</summary>
    [Fact]
    public void TheSameSpeedrun_WonBeforeTheseRules()
    {
        var old = GameDataLoader.LoadFromDirectory(RepoPaths.File("playtests", "2026-12-22", RecordedData.FolderName));

        Speedrun(old, 1, 7).Events.OfType<MissionCompleted>().Should().ContainSingle();
    }

    [Theory]
    [InlineData("natural")]
    [InlineData("uniforms")]
    public void Playtest3_StillReplaysExactly_UnderItsOwnData(string run)
    {
        var path = RepoPaths.File("playtests", "2026-12-22", run + ".json");
        var recording = RunRecording.Load(path);
        var world = ReplayRunner.CreateWorld(RecordedData.Find(path, recording, Config)!, recording);
        var replay = new ReplayRunner(world, recording);
        while (!replay.Finished) { replay.BeforeTick(); world.Tick(); }

        replay.Verify().Should().BeEmpty();
    }
}
