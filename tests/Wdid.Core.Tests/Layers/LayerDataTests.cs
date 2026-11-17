using Wdid.Core.Config;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Layers;

/// <summary>What <c>layers.json</c> may say (validator), how it is loaded, and how scripts and the notice readout cope with a layer change.</summary>
public sealed class LayerDataTests
{
    private static readonly GameConfig Good = TestWorlds.DefaultConfig;

    private static GameConfig WithLayer(int number, Func<LayerConfig, LayerConfig> change)
    {
        var layers = Good.Layers!.Layers.ToList();
        layers[number - 1] = change(layers[number - 1]);
        return Good with { Layers = new LayersConfig { Layers = layers } };
    }

    private static IReadOnlyList<string> Errors(GameConfig config) => ConfigValidator.Validate(config);

    private static NpcConfig Watcher(string id, int x, int y) => TestWorlds.Npc(id, x, y);

    [Fact]
    public void DefaultLayers_AreValid() => Errors(Good).Should().BeEmpty();

    [Fact]
    public void NoLayersAtAll_IsReported() =>
        Errors(Good with { Layers = new LayersConfig { Layers = Array.Empty<LayerConfig>() } }).Should().Contain(e => e.Contains("no layers"));

    [Fact]
    public void TheFirstLayer_MustBeTheBaseBalance_AndCannotThrowAnyoneOut()
    {
        Errors(WithLayer(1, l => l with { SuspicionGainScale = 1.1f })).Should().ContainSingle(e => e.Contains("layer 1") && e.Contains("base balance"));
        Errors(WithLayer(1, l => l with { ExtraWatchers = new[] { Watcher("extra", 12, 16) } })).Should().Contain(e => e.Contains("base balance"));
        Errors(WithLayer(1, l => l with { CollapsesToKick = 2 })).Should().ContainSingle(e => e.Contains("no layer above"));
        Errors(WithLayer(1, l => l with { Distortion = 0.2f, PaletteShift = 0.1f })).Should().BeEmpty("how the first layer looks is free");
    }

    [Fact]
    public void Scales_MustBePositive_AndPresentationValuesInRange()
    {
        Errors(WithLayer(2, l => l with { NormWeightScale = 0 })).Should().Contain(e => e.Contains("normWeightScale"));
        Errors(WithLayer(2, l => l with { SuspicionGainScale = -1 })).Should().Contain(e => e.Contains("suspicionGainScale"));
        Errors(WithLayer(3, l => l with { VisionRangeScale = 0 })).Should().Contain(e => e.Contains("layer 3") && e.Contains("visionRangeScale"));
        Errors(WithLayer(2, l => l with { TensionScale = float.NaN })).Should().Contain(e => e.Contains("tensionScale"));
        Errors(WithLayer(2, l => l with { SuspicionDecayScale = 0 })).Should().BeEmpty("a layer that never forgets is allowed");
        Errors(WithLayer(2, l => l with { Distortion = 1.5f })).Should().Contain(e => e.Contains("distortion"));
        Errors(WithLayer(2, l => l with { PaletteShift = 0.7f })).Should().Contain(e => e.Contains("paletteShift"));
        Errors(WithLayer(2, l => l with { CollapsesToKick = -1 })).Should().Contain(e => e.Contains("collapsesToKick"));
        Errors(WithLayer(2, l => l with { Id = "surface" })).Should().Contain(e => e.Contains("unique id"));
        Errors(WithLayer(2, l => l with { Name = " " })).Should().Contain(e => e.Contains("needs a name"));
    }

    [Fact]
    public void VisionAndShockScales_MustStayWithinWhatSightAllows()
    {
        Errors(WithLayer(3, l => l with { VisionAngleScale = 3.1f })).Should().Contain(e => e.Contains("179"));
        // threshold 0.6 at full strength 1.0: from scale 2.5 on the threshold is 0 or less — every glimpse would shock
        Errors(WithLayer(3, l => l with { ShockRadiusScale = 2.6f })).Should().Contain(e => e.Contains("shockRadiusScale") && e.Contains("beyond sight"));
        Errors(WithLayer(3, l => l with { ShockRadiusScale = 2.4f })).Should().BeEmpty();
    }

    [Fact]
    public void ExtraWatchers_AreValidatedLikeAnyProjection_InTheLayerTheyBelongTo()
    {
        Errors(WithLayer(2, l => l with { ExtraWatchers = new[] { Watcher("in_a_wall", 0, 0) } }))
            .Should().Contain(e => e.StartsWith("layers: layer 2 ('beneath')") && e.Contains("'in_a_wall' starts on a non-walkable tile"));
        Errors(WithLayer(2, l => l with { ExtraWatchers = new[] { Watcher("chef", 12, 16) } }))
            .Should().Contain(e => e.Contains("layer 2") && e.Contains("duplicate id 'chef'"));
        Errors(WithLayer(3, l => l with { ExtraWatchers = new[] { TestWorlds.Npc("pacer", 12, 16, extraStops: (0, 0)) } }))
            .Should().Contain(e => e.Contains("layer 3") && e.Contains("routine tile (0,0) is not walkable"));
    }

    [Fact]
    public void ExtraWatchers_MayNotStandWhereThePlayerAppears_NorCarryTheMission()
    {
        var start = (Good.Level.PlayerStartX, Good.Level.PlayerStartY);
        var checkpoint = Good.Mission.Steps[1];
        var spot = Good.Level.HidingSpots[0];

        Errors(WithLayer(2, l => l with { ExtraWatchers = new[] { Watcher("w", start.Item1, start.Item2) } })).Should().Contain(e => e.Contains("the player start"));
        Errors(WithLayer(2, l => l with { ExtraWatchers = new[] { Watcher("w", checkpoint.CheckpointX, checkpoint.CheckpointY) } }))
            .Should().Contain(e => e.Contains($"checkpoint of step '{checkpoint.Id}'"));
        Errors(WithLayer(2, l => l with { ExtraWatchers = new[] { Watcher("w", spot.X, spot.Y) } })).Should().Contain(e => e.Contains($"hiding spot '{spot.Id}'"));
        Errors(WithLayer(2, l => l with { ExtraWatchers = new[] { Watcher("w", 12, 16) with { Contact = true } } })).Should().Contain(e => e.Contains("may not be a contact"));
        Errors(WithLayer(2, l => l with { ExtraWatchers = new[] { Watcher("w", 12, 16) with { ChecksTickets = true } } })).Should().Contain(e => e.Contains("ticket inspector"));
    }

    [Fact]
    public void LayersFile_IsPartOfTheDataVersion_AndAFolderWithoutItKeepsItsOldVersion()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Data");
        string Read(string name) => File.ReadAllText(Path.Combine(folder, name));
        var four = GameDataLoader.DataVersionOf(Read(GameDataLoader.BalanceFile), Read(GameDataLoader.NormsFile), Read(GameDataLoader.MissionFile), Read(GameDataLoader.LevelFile));

        Good.DataVersion.Should().NotBe(four, "changing a layer must invalidate recordings like any other balance change");
        Good.DataVersion.Should().Be(GameDataLoader.LoadFromDirectory(folder).DataVersion);
        GameDataLoader.DataVersionOf("a", "b", "c", "d", (GameDataLoader.LayersFile, null)).Should().Be(GameDataLoader.DataVersionOf("a", "b", "c", "d"));

        var withoutLayers = Path.Combine(Path.GetTempPath(), "wdid-no-layers-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(withoutLayers);
        try
        {
            foreach (var name in new[] { GameDataLoader.BalanceFile, GameDataLoader.NormsFile, GameDataLoader.MissionFile, GameDataLoader.LevelFile })
                File.Copy(Path.Combine(folder, name), Path.Combine(withoutLayers, name));

            var plain = GameDataLoader.LoadFromDirectory(withoutLayers);

            plain.Layers.Should().BeNull();
            plain.DataVersion.Should().Be(four);
        }
        finally
        {
            Directory.Delete(withoutLayers, recursive: true);
        }
    }

    [Fact]
    public void MisspeltLayerKey_FailsAtLoad()
    {
        var act = () => GameDataLoader.Parse<LayersConfig>("""{ "layers": [ { "id": "a", "name": "A", "normWeightScael": 1 } ] }""", "layers.json");

        act.Should().Throw<InvalidDataException>().WithMessage("layers.json*");
    }

    [Fact]
    public void Script_CanDescend_WaitForALayer_AndStopsWhenThrownOut()
    {
        var script = CommandScript.Parse("""
            { "name": "t", "steps": [
              { "do": "descend" },
              { "wait": "layer", "count": 2, "timeout": 2 },
              { "wait": "seconds", "seconds": 60 }
            ] }
            """);
        var world = World.CreateNew(Good, 1);
        world.State.Mission.Completed = true;
        var runner = new ScriptRunner(world, script);
        runner.Done.Should().BeFalse("the mission is complete, but the script still descends");

        for (var i = 0; i < 10; i++) { runner.BeforeTick(); world.Tick(); }
        world.State.Layer.Number.Should().Be(2);
        runner.Timeouts.Should().Be(0);
        runner.Finished.Should().BeFalse();

        for (var collapse = 0; collapse < 2; collapse++)
        {
            foreach (var n in world.State.Npcs) n.Suspicion = 1f;
            world.State.Dream.AttackPressure = 100;
            runner.BeforeTick();
            world.Tick();
        }

        runner.BeforeTick();
        world.Tick();
        runner.BeforeTick();

        world.State.Layer.Number.Should().Be(1);
        runner.KickedOut.Should().BeTrue();
        runner.Finished.Should().BeTrue();
        runner.Failed.Should().BeFalse("being thrown out is an outcome, not a timed-out wait");
        runner.Report.Should().Contain("thrown out of layer 2");
    }

    [Fact]
    public void NoticeReadout_FollowsTheTownIntoAnotherLayer()
    {
        var world = World.CreateNew(Good, 1);
        var readout = new NoticeReadout(world);
        world.Run(5);
        readout.Update();
        world.State.Mission.Completed = true;
        world.Enqueue(new Wdid.Core.Commands.DescendCommand());
        world.Tick();

        var act = () => readout.Update();

        act.Should().NotThrow();
        var last = world.State.Npcs.Count - 1;
        world.State.Npcs.Count.Should().BeGreaterThan(Good.Level.Npcs.Count, "layer 2 brought Projections the readout had no slot for");
        readout.IsWitness(last).Should().BeFalse();
        readout.AlarmedBy(last).Should().Be(-1);
        readout.PulseTick.Should().Be(-1, "what was noticed belongs to the layer that is gone");
        readout.Watchers.Should().Be(world.State.Npcs.Count(n => n.SeesPlayer && !world.Context.Lookup.Npcs[n.Id].Contact));
        world.State.Npcs.Should().Contain(n => n.Mood == NpcMood.Friendly);
    }
}
