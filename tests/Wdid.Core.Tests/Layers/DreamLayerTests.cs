using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Layers;
using Wdid.Core.Randomness;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Tests.Support;
using Wdid.Judgment;

namespace Wdid.Core.Tests.Layers;

/// <summary>
/// The rules of depth: finishing the mission lets you descend into a fresh town under a new seed, finishing the last
/// layer wins the dream, and collapsing too often in a layer throws you back up one.
/// </summary>
public sealed class DreamLayerTests
{
    private static readonly GameConfig Config = TestWorlds.DefaultConfig;

    private static (World World, List<IWorldEvent> Events) Start(int layer = 1, GameConfig? config = null)
    {
        var bus = new EventBus();
        var events = new List<IWorldEvent>();
        bus.Subscribe(events.Add);
        return (World.CreateNew(config ?? Config, 7, bus, startLayer: layer), events);
    }

    /// <summary>Marks the mission as finished without playing it (the scripted runs play it for real).</summary>
    private static void FinishMission(World world)
    {
        world.State.Mission.StepIndex = world.Config.Mission.Steps.Count - 1;
        world.State.Mission.Completed = true;
        world.State.Mission.CompletedTick = world.State.Tick;
    }

    private static void Descend(World world)
    {
        world.Enqueue(new DescendCommand());
        world.Tick();
    }

    private static void Collapse(World world) => TestWorlds.Collapse(world);

    [Fact]
    public void Descend_DoesNothing_UntilTheMissionIsFinished()
    {
        var (world, events) = Start();
        world.Run(20);

        Descend(world);

        world.State.Layer.Number.Should().Be(1);
        world.CanDescend.Should().BeFalse();
        events.OfType<LayerChanged>().Should().BeEmpty();
    }

    [Fact]
    public void FinishingTheMission_ThenDescending_StartsAFreshTownOneLayerDeeper()
    {
        var (world, events) = Start();
        world.Run(40);
        world.State.Dream.HostileEpisodes = 2; // the run's counters must survive
        world.State.Player.Inventory.Add("briefcase");
        var logBefore = world.State.Log.Count;
        var rngBefore = world.State.RngState;
        FinishMission(world);
        world.CanDescend.Should().BeTrue();
        var tick = world.State.Tick;

        Descend(world);

        var s = world.State;
        s.Layer.Number.Should().Be(2);
        s.Layer.StartTick.Should().Be(tick);
        s.Tick.Should().Be(tick + 1, "time goes on: one run, one clock");
        s.Mission.Completed.Should().BeFalse();
        s.Mission.StepIndex.Should().Be(0, "same mission, from its first step");
        world.Context.CurrentStep.Id.Should().Be("order_coffee");
        s.Player.Inventory.Should().BeEmpty();
        s.Everyone.Should().HaveCount(Config.Level.Npcs.Count + Config.Layers!.Layers[1].ExtraWatchers.Count - 1,
            "layer 2's watchers, minus the one a clean stay on the surface keeps away (see VerdictCarryTests)");
        s.Npcs.Should().Contain(n => n.Id == "queue_watcher");
        world.Context.Lookup.Npcs.Should().ContainKey("queue_watcher");
        s.RngState.Should().NotBe(rngBefore, "a new seed");
        s.Dream.HostileEpisodes.Should().Be(2);
        s.Log.Count.Should().BeGreaterThan(logBefore, "the log goes on too");
        s.Log.Query(new ActionQuery { ActionType = ActionTypes.LayerStart }).Should().ContainSingle()
            .Which.Get("layer").Should().Be("2");
        s.Layer.History.Should().ContainSingle().Which.Should().Match<LayerVisit>(v => v.Layer == 1 && v.FromTick == 0 && v.ToTick == tick - 1 && !v.KickedOut);
        events.OfType<LayerChanged>().Should().ContainSingle().Which.Should().Be(new LayerChanged(tick, 1, 2, false));
        events.OfType<MissionStepStarted>().Last().StepId.Should().Be("order_coffee");
        world.Config.Balance.Suspicion.Gain.Should().BeGreaterThan(Config.Balance.Suspicion.Gain, "the world now runs on layer 2's config");
        world.LoadedConfig.Should().BeSameAs(Config);
    }

    [Fact]
    public void EveryDescent_GetsItsOwnSeed_AndTheSameRunGetsTheSameOnes()
    {
        ulong SeedAfterDescent(ulong runSeed)
        {
            var world = World.CreateNew(Config, runSeed);
            world.Run(10);
            FinishMission(world);
            Descend(world);
            return LayerTransition.SeedFor(world.State.RngState, 3);
        }

        SeedAfterDescent(7).Should().Be(SeedAfterDescent(7));
        SeedAfterDescent(7).Should().NotBe(SeedAfterDescent(8));
        LayerTransition.SeedFor(1, 2).Should().NotBe(LayerTransition.SeedFor(1, 3));
    }

    [Fact]
    public void FinishingTheDeepestLayer_WinsTheDream_AndThereIsNowhereFurtherDown()
    {
        var (world, events) = Start(layer: 3);
        world.State.Layer.Number.Should().Be(3);
        world.Context.IsDeepestLayer.Should().BeTrue();
        FinishMission(world);

        world.DreamWon.Should().BeTrue();
        world.CanDescend.Should().BeFalse();
        Descend(world);

        world.State.Layer.Number.Should().Be(3);
        world.State.Mission.Completed.Should().BeTrue();
        events.OfType<LayerChanged>().Should().BeEmpty();
    }

    [Fact]
    public void DataWithoutLayers_FinishingTheMissionIsTheWholeDream()
    {
        var (world, _) = Start(config: Config with { Layers = null });
        world.LayerCount.Should().Be(1);
        FinishMission(world);

        world.DreamWon.Should().BeTrue();
        world.CanDescend.Should().BeFalse();
    }

    [Fact]
    public void FirstCollapseInALayer_RewindsTheStep_TheSecondThrowsYouUpOneLayer()
    {
        var (world, events) = Start(layer: 2);
        world.Run(10);

        Collapse(world);

        world.State.Layer.Number.Should().Be(2, "the first collapse only rewinds the step");
        world.State.Layer.KickPending.Should().BeFalse();
        world.Run(5);
        world.State.Layer.Number.Should().Be(2);

        Collapse(world);
        world.State.Layer.KickPending.Should().BeTrue("the collapse itself still rewinds; the layer changes with the next tick");
        var tick = world.State.Tick;
        world.Tick();

        var s = world.State;
        s.Layer.Number.Should().Be(1);
        s.Layer.KickPending.Should().BeFalse();
        s.Mission.StepIndex.Should().Be(0, "the mission starts again up there");
        s.Everyone.Should().HaveCount(Config.Level.Npcs.Count, "layer 2's watchers are gone");
        s.Npcs.Should().OnlyContain(n => n.Suspicion == 0 && n.Mood == NpcMood.Friendly);
        s.Dream.Collapses.Should().Be(2);
        s.Layer.History.Should().ContainSingle().Which.Should().Match<LayerVisit>(v => v.Layer == 2 && v.FromTick == 0 && v.ToTick == tick - 1 && v.KickedOut);
        events.OfType<LayerChanged>().Should().ContainSingle().Which.Should().Be(new LayerChanged(tick, 2, 1, true));
        world.Config.Should().BeSameAs(Config, "back on the base balance");
    }

    [Fact]
    public void CollapsesCountPerStay_NotPerRun()
    {
        var (world, _) = Start(layer: 2);
        Collapse(world); // one in layer 2
        FinishMission(world);
        Descend(world);
        world.State.Layer.Number.Should().Be(3);

        Collapse(world);
        world.Run(3);

        world.State.Layer.Number.Should().Be(3, "this is layer 3's first collapse, whatever happened above");
    }

    [Fact]
    public void TheFirstLayer_StartsOver_OnTheSecondCollapse()
    {
        var (world, events) = Start();
        world.State.Mission.StepIndex = 1;
        Collapse(world);
        world.Run(3);
        world.State.Mission.StepIndex.Should().Be(1, "the first collapse only rewinds the step");
        world.State.Layer.IsPristine.Should().BeTrue();

        Collapse(world);
        world.Tick();

        world.State.Layer.Number.Should().Be(1, "there is no layer above the first");
        world.State.Mission.StepIndex.Should().Be(0, "the layer starts over");
        world.State.Npcs.Should().OnlyContain(n => n.Suspicion == 0);
        world.State.Layer.History.Should().ContainSingle().Which.Should().Match<LayerVisit>(v => v.Layer == 1 && v.KickedOut);
        events.OfType<LayerChanged>().Should().ContainSingle().Which.Should().Match<LayerChanged>(l => l.FromLayer == 1 && l.ToLayer == 1 && l.KickedOut);

        Collapse(world);
        world.Run(3);
        world.State.Layer.History.Should().ContainSingle("the new stay counts its own collapses");
    }

    [Fact]
    public void CollapsesToKick_IsConfigurablePerLayer()
    {
        var layers = Config.Layers!.Layers.ToList();
        layers[1] = layers[1] with { CollapsesToKick = 1 };
        layers[2] = layers[2] with { CollapsesToKick = 0 };
        var config = Config with { Layers = new LayersConfig { Layers = layers } };

        var (strict, _) = Start(layer: 2, config);
        Collapse(strict);
        strict.Tick();
        strict.State.Layer.Number.Should().Be(1, "collapsesToKick 1: the first collapse already throws you out");

        var (lenient, _) = Start(layer: 3, config);
        for (var i = 0; i < 3; i++)
        {
            Collapse(lenient);
            lenient.Run(2);
        }

        lenient.State.Layer.Number.Should().Be(3, "collapsesToKick 0: never");
    }

    [Fact]
    public void FreshRun_SavesNoLayerState_SoRunsFromBeforeLayersKeepTheirStateHash()
    {
        var world = World.CreateNew(Config, 3);
        world.Run(50);

        var json = WorldStateSerializer.Serialize(world.State);

        json.Should().NotContain("\"layer\"");
        WorldStateSerializer.Deserialize(json).Layer.Number.Should().Be(1);
        var plain = World.CreateNew(Config with { Layers = null }, 3);
        plain.Run(50);
        json.Should().Be(WorldStateSerializer.Serialize(plain.State), "layer 1 of the layered game is the game without layers");
    }

    [Fact]
    public void WorldState_RoundTripsWithTheLayer_AndALoadedWorldContinuesInIt()
    {
        var (original, _) = Start(layer: 2);
        original.Run(30);
        Collapse(original);
        FinishMission(original);
        Descend(original);
        original.Run(200);

        var json = WorldStateSerializer.Serialize(original.State);
        var restored = WorldStateSerializer.Deserialize(json);

        WorldStateSerializer.Serialize(restored).Should().Be(json);
        restored.Layer.Number.Should().Be(3);
        restored.Layer.History.Should().ContainSingle(v => v.Layer == 2 && !v.KickedOut);
        restored.Layer.CollapsesAtStart.Should().Be(1);

        var loaded = new World(Config, restored, new SplitMix64Random(0), new EventBus());
        loaded.Config.Level.Npcs.Should().HaveCount(original.Config.Level.Npcs.Count, "the loaded world plays layer 3's config");
        original.Run(400);
        loaded.Run(400);
        WorldStateSerializer.Serialize(loaded.State).Should().Be(WorldStateSerializer.Serialize(original.State));
    }

    [Fact]
    public void LayerReport_ListsEveryStayWithItsOwnNumbers()
    {
        var (world, _) = Start(layer: 2);
        world.Run(40);
        Collapse(world);
        world.Run(10);
        Collapse(world);
        world.Run(20); // thrown out into layer 1, 19 ticks ago

        var stays = LayerReport.Stays(world);

        stays.Select(s => (s.Layer, s.Outcome)).Should().Equal((2, LayerOutcome.KickedOut), (1, LayerOutcome.InProgress));
        stays[0].Summary.DreamCollapses.Should().Be(2);
        stays[0].Name.Should().Be(Config.Layers!.Layers[1].Name);
        stays[1].Summary.DreamCollapses.Should().Be(0, "a stay only counts what happened in it");
        stays[1].FromTick.Should().Be(stays[0].ToTick + 1);
        stays[1].Seconds.Should().BeApproximately((world.State.Tick - stays[1].FromTick) * world.TickSeconds, 1e-6);
    }
}
