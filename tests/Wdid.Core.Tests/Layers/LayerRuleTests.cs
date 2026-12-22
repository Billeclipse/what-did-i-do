using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Layers;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Layers;

/// <summary>
/// P2: every layer has one rule of its own that the player finds out alone — layer 2's cabinet does not bend, layer 3's
/// people look into hiding places — and what those rules are for: a uniform is worth wearing in every layer.
/// </summary>
public sealed class LayerRuleTests
{
    private static readonly GameConfig Good = TestWorlds.DefaultConfig;

    private static (World World, List<IWorldEvent> Events) Start(int layer, GameConfig? config = null)
    {
        var bus = new EventBus();
        var events = new List<IWorldEvent>();
        bus.Subscribe(events.Add);
        return (World.CreateNew(config ?? Good, 7, bus, startLayer: layer), events);
    }

    private static (World World, List<IWorldEvent> Events) Play(string script, ulong seed, int layer = 1)
    {
        var bus = new EventBus();
        var events = new List<IWorldEvent>();
        bus.Subscribe(events.Add);
        var world = World.CreateNew(Good, seed, bus, startLayer: layer);
        var runner = new ScriptRunner(world, CommandScript.Load(RepoPaths.File("scripts", script)));
        while (!runner.Done) { runner.BeforeTick(); world.Tick(); }
        return (world, events);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    public void BelowTheFirstLayer_TheCabinetResistsBend_ButTheKeyStillOpensIt(int layer, bool resists)
    {
        var (world, events) = Start(layer);
        world.State.Player.Position = new GridPos(17, 2).Center;
        world.Enqueue(new BendCommand());
        world.Tick();

        var cabinet = world.State.Props.Single(p => p.Id == "kitchen_cabinet");
        cabinet.Unlocked.Should().Be(!resists);
        cabinet.Bent.Should().Be(!resists);
        events.OfType<BendResisted>().Should().HaveCount(resists ? 1 : 0);
        world.State.Log.Query(new() { ActionType = ActionTypes.Bend }).Should().ContainSingle("it groans either way");
        if (!resists) return;

        world.Enqueue(new InteractCommand());
        world.Tick();
        events.OfType<HintShown>().Should().ContainSingle().Which.Text.Should().Contain("find the").And.NotContain("bend it open");

        world.State.Player.Inventory.Add("kitchen_key");
        world.Enqueue(new InteractCommand());
        world.Tick();
        world.State.Player.Inventory.Should().Contain("briefcase");
    }

    [Fact]
    public void TheThirdLayer_HasHunters_WhoSearchHidingPlacesInOtherZones_AndLeaveTheParkAlone()
    {
        LayerComposer.Compose(Good, 1).Level.Npcs.Should().NotContain(n => n.Hunts);
        LayerComposer.Compose(Good, 2).Level.Npcs.Should().NotContain(n => n.Hunts, "it is the third layer's rule");

        var hunters = LayerComposer.Compose(Good, 3).Level.Npcs.Where(n => n.Hunts).ToList();
        var map = Start(3).World.Map;

        hunters.Select(n => n.Id).Should().BeEquivalentTo("station_guard", "platform_watcher", "kitchen_door_watcher");
        hunters.Should().OnlyContain(n => n.Routine.Select(s => map.TileAt(new GridPos(s.X, s.Y)).ZoneId).Distinct().Count() > 1, "they patrol between zones");
        hunters.SelectMany(n => n.Routine).Select(s => s.Inspect).Where(s => s is not null)
            .Should().BeEquivalentTo("phone_booth", "kiosk_back", "platform_crowd", "restroom");
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void HidingInThePhoneBoothForAMinute_IsOnlySafeAboveTheThirdLayer(int layer, bool found)
    {
        var (world, events) = Start(layer);
        world.State.Player.Position = new GridPos(24, 14).Center;
        world.Enqueue(new HideCommand());
        for (var i = 0; i < 1200 && !(found && events.OfType<PlayerSpotted>().Any()); i++) world.Tick();

        world.State.Player.Hidden.Should().Be(!found);
        events.OfType<PlayerSpotted>().Should().HaveCount(found ? 1 : 0);
        if (found) events.OfType<DreamTurnedHostile>().Should().ContainSingle("nobody was suspicious: the hunter simply looked");
    }

    [Theory]
    [MemberData(nameof(ScriptedRunTests.SweptSeeds), MemberType = typeof(ScriptedRunTests))]
    public void CarefulWithAUniform_BeatsCarefulWithoutOne_InEveryLayer(ulong seed)
    {
        var (plain, plainEvents) = Play("careful-layers.json", seed);
        var (role, roleEvents) = Play("careful-role-layers.json", seed);

        plain.DreamWon.Should().BeTrue();
        role.DreamWon.Should().BeTrue();
        (plain.State.Dream.HostileEpisodes + role.State.Dream.HostileEpisodes).Should().Be(0);
        var (without, with) = (LayerReport.Stays(plain), LayerReport.Stays(role));
        for (var i = 0; i < 3; i++) with[i].Seconds.Should().BeLessThan(without[i].Seconds - 5, $"layer {i + 1}");
        foreach (var (world, events) in new[] { (plain, plainEvents), (role, roleEvents) })
        {
            var start = events.OfType<MissionStepStarted>().Where(e => e.StepId == "hand_over").ElementAt(1).Tick;
            var end = events.OfType<MissionCompleted>().ElementAt(1).Tick;
            ((end - start) * world.TickSeconds).Should().BeLessThanOrEqualTo(15f, "layer 2 must not make anyone stand about to hand over");
        }
    }

    [Theory]
    [MemberData(nameof(LayersAndSeeds))]
    public void ASpeedrun_FinishesNoLayer(int layer, ulong seed)
    {
        var (world, events) = Play("speedrun.json", seed, layer);

        events.OfType<MissionCompleted>().Should().BeEmpty();
        LayerReport.Stays(world)[0].Outcome.Should().Be(LayerOutcome.KickedOut);
    }

    public static TheoryData<int, ulong> LayersAndSeeds
    {
        get
        {
            var data = new TheoryData<int, ulong>();
            foreach (var layer in new[] { 1, 2, 3 })
                foreach (var seed in new ulong[] { 1, 2, 3, 4, 5, 7 }) data.Add(layer, seed);
            return data;
        }
    }

    [Fact]
    public void ChangedPeople_BendProofProps_AndHunters_AreValidated()
    {
        IReadOnlyList<string> Errors(int number, Func<LayerConfig, LayerConfig> change)
        {
            var layers = Good.Layers!.Layers.ToList();
            layers[number - 1] = change(layers[number - 1]);
            return ConfigValidator.Validate(Good with { Layers = new LayersConfig { Layers = layers } });
        }

        NpcConfig Hunter(string spot, int x, int y) => TestWorlds.Npc("hunter", x, y) with
        {
            Routine = new[] { new RoutineStepConfig { X = x, Y = y, Wait = 1, Activity = "search", Inspect = spot } },
        };

        Errors(1, l => l with { BendProof = new[] { "kitchen_cabinet" } }).Should().Contain(e => e.Contains("base balance"));
        Errors(2, l => l with { BendProof = new[] { "nothing" } }).Should().Contain(e => e.Contains("no bendable prop 'nothing'"));
        Errors(2, l => l with { ChangedNpcs = new[] { TestWorlds.Npc("nobody", 12, 16) } }).Should().Contain(e => e.Contains("no NPC 'nobody'"));
        Errors(2, l => l with { ChangedNpcs = new[] { TestWorlds.Npc("gate_guard", 43, 7) } }).Should().Contain(e => e.Contains("must keep its job"));
        Errors(2, l => l with { ExtraWatchers = new[] { Hunter("nowhere", 24, 15) } }).Should().Contain(e => e.Contains("unknown hiding spot 'nowhere'"));
        Errors(2, l => l with { ExtraWatchers = new[] { Hunter("phone_booth", 24, 17) } }).Should().Contain(e => e.Contains("must be a tile beside it"));
    }
}
