using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Layers;
using Wdid.Core.Recording;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Layers;

/// <summary>
/// The layers as played: the careful script goes all the way down unseen, the existing scripts behave in layer 1 exactly
/// as they did before layers existed, the same scripts get into trouble sooner the deeper they start, and a run through
/// several layers records and replays exactly.
/// </summary>
public sealed class LayerScenarioTests
{
    private static readonly GameConfig Config = TestWorlds.DefaultConfig;

    private static (World World, List<IWorldEvent> Events, ScriptRunner Runner) Play(string script, ulong seed, int layer = 1,
        GameConfig? config = null, bool record = false)
    {
        var bus = new EventBus();
        var events = new List<IWorldEvent>();
        bus.Subscribe(events.Add);
        var world = World.CreateNew(config ?? Config, seed, bus, startLayer: layer);
        if (record) world.Recorder = new CommandRecorder(seed, layer);
        var runner = new ScriptRunner(world, CommandScript.Load(RepoPaths.File("scripts", script)));
        while (!runner.Done) { runner.BeforeTick(); world.Tick(); }
        return (world, events, runner);
    }

    [Theory]
    [MemberData(nameof(ScriptedRunTests.SweptSeeds), MemberType = typeof(ScriptedRunTests))]
    public void CarefulPlayer_GoesAllTheWayDown_WithoutEverTurningTheDreamHostile(ulong seed)
    {
        var (world, events, runner) = Play("careful-layers.json", seed);

        runner.ShouldHaveNoRequiredTimeouts();
        runner.KickedOut.Should().BeFalse();
        world.DreamWon.Should().BeTrue();
        events.OfType<DreamWon>().Should().ContainSingle();
        events.OfType<MissionCompleted>().Should().HaveCount(3);
        world.State.Dream.HostileEpisodes.Should().Be(0);
        world.State.Dream.Collapses.Should().Be(0);

        var stays = LayerReport.Stays(world);
        stays.Select(s => (s.Layer, s.Outcome)).Should().Equal((1, LayerOutcome.Completed), (2, LayerOutcome.Completed), (3, LayerOutcome.Completed));
        stays.Should().OnlyContain(s => s.FirstHostileSeconds == null && s.Summary.NoticedAnomalies == 0,
            "careful means: nobody who matters ever sees anything strange");
        stays.Should().OnlyContain(s => s.Summary.Anomalies > 0, "the mission still needs its strange acts in every layer");
        stays.Sum(s => s.Summary.Anomalies).Should().Be(LayerSummaryOfWholeRun(world));
    }

    private static int LayerSummaryOfWholeRun(World world) =>
        Wdid.Core.Summary.LevelSummaryBuilder.Build(world.Config, world.State.Log, world.State.Tick).Anomalies;

    /// <summary>
    /// "Layer 1 = today's balance exactly": every repository script ends in the byte-identical state with and without
    /// <c>layers.json</c>.
    /// </summary>
    [Theory]
    [InlineData("sneaky.json", 7UL)]
    [InlineData("human.json", 1UL)]
    [InlineData("chaotic.json", 7UL)]
    [InlineData("chaotic.json", 4UL)]
    [InlineData("caught-then-careful.json", 2UL)]
    [InlineData("fail-minigame.json", 3UL)]
    [InlineData("run-through-cafe.json", 5UL)]
    public void LayerOne_IsTheGameWithoutLayers(string script, ulong seed)
    {
        var (layered, _, _) = Play(script, seed);
        var (plain, _, _) = Play(script, seed, config: Config with { Layers = null });

        WorldStateSerializer.Serialize(layered.State).Should().Be(WorldStateSerializer.Serialize(plain.State));
        layered.State.Tick.Should().BeGreaterThan(100);
    }

    /// <summary>The same normal-but-careless play gets into trouble sooner in every layer down.</summary>
    [Theory]
    [InlineData(1UL)]
    [InlineData(7UL)]
    public void HumanPlay_TurnsTheDreamHostileSooner_TheDeeperItStarts(ulong seed)
    {
        double FirstHostile(int layer) =>
            LayerReport.Stays(Play("human.json", seed, layer).World)[0].FirstHostileSeconds ?? double.MaxValue;

        var (one, two, three) = (FirstHostile(1), FirstHostile(2), FirstHostile(3));

        one.Should().BeLessThan(30);
        two.Should().BeLessThan(one);
        three.Should().BeLessThanOrEqualTo(two);
    }

    /// <summary>Careless play that only costs one rewind on the surface is thrown out of the deeper layers.</summary>
    [Theory]
    [InlineData(2, 1UL)]
    [InlineData(2, 7UL)]
    [InlineData(3, 1UL)]
    [InlineData(3, 7UL)]
    public void CarelessPlay_IsThrownOutOfADeeperLayer(int layer, ulong seed)
    {
        var (world, events, runner) = Play("chaotic.json", seed, layer);

        runner.KickedOut.Should().BeTrue();
        events.OfType<LayerChanged>().Should().ContainSingle().Which.Should().Match<LayerChanged>(c => c.FromLayer == layer && c.ToLayer == layer - 1 && c.KickedOut);
        world.State.Layer.Number.Should().Be(layer - 1);
        var stay = LayerReport.Stays(world)[0];
        stay.Outcome.Should().Be(LayerOutcome.KickedOut);
        stay.Summary.DreamCollapses.Should().Be(Config.Layers!.Layers[layer - 1].CollapsesToKick);
        stay.FirstHostileSeconds.Should().BeLessThan(10.1, "on the surface the same script takes 10.1 s to turn the café hostile");
    }

    [Fact]
    public void ARunThroughAllThreeLayers_RecordsTheDescents_AndReplaysToTheIdenticalState()
    {
        var (original, _, _) = Play("careful-layers.json", 7, record: true);
        var recording = RunRecording.Parse(original.Recorder!.ToRecording(original, "test").ToJson());

        recording.Commands.Count(c => c.Command is DescendCommand).Should().Be(2);
        recording.Summary.Layer.Should().Be(3);
        recording.Summary.MissionCompleted.Should().BeTrue();
        recording.StartLayer.Should().Be(1);

        var world = ReplayRunner.CreateWorld(Config, recording);
        var replay = new ReplayRunner(world, recording);
        while (!replay.Done) { replay.BeforeTick(); world.Tick(); }

        replay.Verify().Should().BeEmpty();
        world.State.Layer.Number.Should().Be(3);
        WorldStateSerializer.Serialize(world.State).Should().Be(WorldStateSerializer.Serialize(original.State));
    }

    [Fact]
    public void ARunThatStartsDeeperAndIsThrownOut_ReplaysExactly_AndATamperedLayerIsAMismatch()
    {
        var (original, _, _) = Play("chaotic.json", 7, layer: 2, record: true);
        var recording = RunRecording.Parse(original.Recorder!.ToRecording(original, "test").ToJson());
        recording.StartLayer.Should().Be(2);
        recording.Summary.Layer.Should().Be(1, "thrown out of layer 2");

        IReadOnlyList<string> Replay(RunRecording r)
        {
            var world = ReplayRunner.CreateWorld(Config, r);
            var replay = new ReplayRunner(world, r);
            while (!replay.Finished) { replay.BeforeTick(); world.Tick(); }
            return replay.Verify();
        }

        Replay(recording).Should().BeEmpty();
        Replay(recording with { StartLayer = 1 }).Should().Contain(d => d.StartsWith("collapses:"), "started on the surface it is another run");
    }

    /// <summary>Recordings from before layers existed still replay exactly: the layer adds nothing to their saved state.</summary>
    [Theory]
    [InlineData("normal")]
    [InlineData("rude")]
    [InlineData("one-person")]
    public void PlaytestRecordings_FromBeforeLayers_StillReplayToTheirRecordedStateHash(string run)
    {
        var path = RepoPaths.File("playtests", "2026-11-14", run + ".json");
        var recording = RunRecording.Load(path);
        var recordedData = RecordedData.Find(path, recording, Config);
        recordedData.Should().NotBeNull();
        recordedData!.Layers.Should().BeNull("the snapshot has no layers.json: one unmodified layer");
        recording.Summary.Layer.Should().Be(1);

        var world = ReplayRunner.CreateWorld(recordedData, recording);
        var replay = new ReplayRunner(world, recording);
        while (!replay.Finished) { replay.BeforeTick(); world.Tick(); }

        replay.Verify().Should().BeEmpty();
    }
}
