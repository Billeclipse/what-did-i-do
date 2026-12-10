using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.MiniGames;
using Wdid.Core.Recording;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Recording;

/// <summary>Recordings of real play must reproduce the run exactly, or the diagnosis built on them is worthless.</summary>
public sealed class RecordingTests
{
    private static readonly GameConfig Config = GameDataLoader.LoadDefault();

    /// <summary>Plays a repository script with a recorder attached, the way the game records a human.</summary>
    private static (World World, RunRecording Recording) RecordScript(string script, ulong seed)
    {
        var world = World.CreateNew(Config, seed);
        world.Recorder = new CommandRecorder(seed);
        var runner = new ScriptRunner(world, CommandScript.Load(RepoPaths.File(script.Split('/'))));
        while (!runner.Finished && !world.State.Mission.Completed) { runner.BeforeTick(); world.Tick(); }
        runner.ShouldHaveNoRequiredTimeouts();
        return (world, world.Recorder.ToRecording(world, "test"));
    }

    private static (World World, IReadOnlyList<string> Differences) Replay(RunRecording recording, bool diagnostics = false)
    {
        var world = ReplayRunner.CreateWorld(Config, recording);
        world.Diagnostics = diagnostics;
        var replay = new ReplayRunner(world, recording);
        while (!replay.Finished) { replay.BeforeTick(); world.Tick(); }
        return (world, replay.Verify());
    }

    [Fact]
    public void EveryCommandType_SurvivesTheRecordingFormat()
    {
        ICommand[] commands =
        {
            new MoveCommand(new Vec2(0.70710677f, -0.70710677f)), new RunCommand(true), new MoveToCommand(3, 4, true),
            new InteractCommand(), new TakeItemCommand("cake"), new TakeItemCommand(), new JumpCommand(), new BendCommand(),
            new HideCommand(), new MiniGameInputCommand(MiniGameInput.Choose(2)), new MiniGameInputCommand(MiniGameInput.Press),
            new DescendCommand(),
        };
        var recording = new RunRecording
        {
            Seed = 42, DataVersion = Config.DataVersion,
            Commands = commands.Select((c, i) => new RecordedCommand(i * 3, c)).ToList(),
            Summary = RunSummary.Of(World.CreateNew(Config, 42)),
        };

        var parsed = RunRecording.Parse(recording.ToJson());

        parsed.Commands.Select(c => c.Command).Should().Equal(commands);
        parsed.Commands.Select(c => c.Tick).Should().Equal(recording.Commands.Select(c => c.Tick));
        parsed.Seed.Should().Be(42);
        parsed.Summary.Should().Be(recording.Summary);
    }

    [Theory]
    [InlineData("scripts/chaotic.json", 7UL)]
    [InlineData("scripts/fail-minigame.json", 3UL)] // mini-game inputs
    [InlineData("scripts/human.json", 1UL)]
    public void RecordedRun_ReplaysToTheIdenticalState(string script, ulong seed)
    {
        var (original, recording) = RecordScript(script, seed);
        recording.Commands.Should().NotBeEmpty();

        var (replayed, differences) = Replay(RunRecording.Parse(recording.ToJson()));

        differences.Should().BeEmpty();
        WorldStateSerializer.Serialize(replayed.State).Should().Be(WorldStateSerializer.Serialize(original.State));
    }

    [Fact]
    public void Diagnostics_OnlyAddEvents_TheyNeverChangeTheRun()
    {
        var (_, recording) = RecordScript("scripts/chaotic.json", 7);
        var events = new List<IWorldEvent>();
        var bus = new EventBus();
        bus.Subscribe(events.Add);
        var world = ReplayRunner.CreateWorld(Config, recording, bus);
        world.Diagnostics = true;
        var replay = new ReplayRunner(world, recording);
        while (!replay.Finished) { replay.BeforeTick(); world.Tick(); }

        replay.Verify().Should().BeEmpty();
        events.OfType<GossipSpread>().Should().NotBeEmpty("the chaotic run makes NPCs watch each other");
        events.OfType<AnomalyNoticed>().Should().OnlyContain(n => n.Gain >= 0 && n.SuspicionAfter <= 1 && n.Repeat >= 1);
    }

    [Fact]
    public void GossipEvents_AreOffInTheGame()
    {
        var (_, recording) = RecordScript("scripts/chaotic.json", 7);
        var events = new List<IWorldEvent>();
        var bus = new EventBus();
        bus.Subscribe(events.Add);
        var world = ReplayRunner.CreateWorld(Config, recording, bus);
        var replay = new ReplayRunner(world, recording);
        while (!replay.Finished) { replay.BeforeTick(); world.Tick(); }

        events.OfType<GossipSpread>().Should().BeEmpty();
    }

    [Fact]
    public void ATamperedRecording_IsReportedAsAMismatch()
    {
        var (_, recording) = RecordScript("scripts/chaotic.json", 7);
        var tampered = recording with { Commands = recording.Commands.Where(c => c.Command is not BendCommand).ToList() };

        Replay(tampered).Differences.Should().Contain(d => d.StartsWith("state hash"));
    }

    [Fact]
    public void ARecordingFromOtherData_IsRefused()
    {
        var (_, recording) = RecordScript("scripts/human.json", 1);

        var act = () => ReplayRunner.CreateWorld(Config, recording with { DataVersion = "000000000000" });

        act.Should().Throw<InvalidDataException>().WithMessage("*data version*");
    }

    private static (World World, ReplayDivergence Divergence) LooseReplay(RunRecording recording, GameConfig config)
    {
        var world = ReplayRunner.CreateLooseWorld(config, recording);
        var replay = new ReplayRunner(world, recording);
        var divergence = new ReplayDivergence(Config, recording);
        while (!replay.Finished && !world.State.Mission.Completed) { replay.BeforeTick(); world.Tick(); divergence.AfterTick(world); }
        return (world, divergence);
    }

    [Fact]
    public void LooseReplay_UnderTheSameData_NeverDiverges()
    {
        var (_, recording) = RecordScript("scripts/human.json", 1);

        var (world, divergence) = LooseReplay(recording, Config);

        divergence.Diverged.Should().BeFalse(divergence.Reason);
        divergence.ReferenceDifferences.Should().BeEmpty("today's code reproduces a recording made with it");
        RunSummary.Of(world).Should().Be(recording.Summary);
    }

    [Fact]
    public void LooseReplay_UnderOtherData_ReportsWhereThePlayersSituationFirstDiffers()
    {
        var (_, recording) = RecordScript("scripts/human.json", 1);
        var faster = Config with { Balance = Config.Balance with { Player = Config.Balance.Player with { WalkSpeed = 3.5f } } };

        var (world, divergence) = LooseReplay(recording, faster);

        world.Config.DataVersion.Should().Be(Config.DataVersion, "built in code from the same files");
        divergence.Diverged.Should().BeTrue();
        divergence.DivergedAtTick.Should().Be(1, "the very first step moves the player further");
        divergence.Reason.Should().Contain("player position");
    }

    [Fact]
    public void DataVersion_IgnoresLineEndings_ButNotContent()
    {
        var lf = GameDataLoader.DataVersionOf("{\n}", "a", "b", "c");

        GameDataLoader.DataVersionOf("{\r\n}", "a", "b", "c").Should().Be(lf);
        GameDataLoader.DataVersionOf("{\n }", "a", "b", "c").Should().NotBe(lf);
        Config.DataVersion.Should().MatchRegex("^[0-9a-f]{12}$");
    }

    [Fact]
    public void ARecording_StoresTheBuildItWasMadeWith()
    {
        var (_, recording) = RecordScript("scripts/human.json", 1);

        recording.Build.Should().Be(BuildInfo.Id);
        RunRecording.Parse(recording.ToJson()).Build.Should().Be(BuildInfo.Id);
    }

    [Fact]
    public void ARecordingFromBeforeBuildIds_StillParses_WithAnUnknownBuild()
    {
        var old = RunRecording.Parse(File.ReadAllText(RepoPaths.File("playtests", "2026-11-14", "careful.json")));

        old.Build.Should().BeEmpty();
        ReplayRunner.BuildDifference(old, "0123456789abcdef").Should().Be("recorded on an unknown build (the recording predates build ids), running 0123456");
    }

    [Fact]
    public void BuildDifference_NamesBothBuilds_OnlyWhenTheyDiffer()
    {
        var (_, recording) = RecordScript("scripts/human.json", 1);
        var made = recording with { Build = "aaaaaaa1111" };

        ReplayRunner.BuildDifference(made, "aaaaaaa1111").Should().BeNull();
        ReplayRunner.BuildDifference(made, "bbbbbbb2222").Should().Be("recorded on build aaaaaaa, running bbbbbbb");
        ReplayRunner.BuildDifference(made, "").Should().Be("recorded on build aaaaaaa, running unknown");
        ReplayRunner.BuildDifference(recording with { Build = "" }, "").Should().NotBeNull("two unknown builds may still differ");
    }
}
