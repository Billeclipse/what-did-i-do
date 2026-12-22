using Wdid.Core.Commands;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Randomness;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

/// <summary>
/// A dream collapse rewinds the current step instead of wiping the slate: items and props go back to how they were when the
/// step began, and the town keeps a little suspicion and all of its wariness — so getting caught never pays.
/// </summary>
public sealed class CollapseRewindTests
{
    /// <summary>A fresh run that has just ordered at the counter: step 2 (find_briefcase) has begun.</summary>
    private static (World World, List<IWorldEvent> Events) InBriefcaseStep()
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig);
        world.State.Player.Position = new Vec2(9.5f, 9.5f);
        world.Tick();
        world.Enqueue(new InteractCommand());
        world.Tick();
        world.Context.CurrentStep.Id.Should().Be("find_briefcase");
        return (world, events);
    }

    private static void ForceCollapse(World world, List<IWorldEvent> events)
    {
        foreach (var n in world.State.Npcs) n.Suspicion = 1f;
        world.State.Dream.AttackPressure = 100;
        world.Tick();
        events.OfType<DreamCollapsed>().Should().ContainSingle();
    }

    private static void PickThePocket(World world, string itemId)
    {
        world.State.Player.Inventory.Add(itemId);
        world.State.Items.Single(i => i.Id == itemId).CarriedBy = ActorIds.Player;
    }

    [Fact]
    public void PickedPocket_IsFullAgain_AfterACollapse_InsteadOfTheKeyLyingOnTheKitchenFloor()
    {
        var (world, events) = InBriefcaseStep();
        var key = world.State.Items.Single(i => i.Id == "kitchen_key");
        key.CarriedBy.Should().Be("chef");
        PickThePocket(world, "kitchen_key");

        ForceCollapse(world, events);

        world.State.Player.Inventory.Should().NotContain("kitchen_key");
        key.CarriedBy.Should().Be("chef", "the key goes back into the chef's pocket");
        key.OnGround.Should().BeFalse("regression: the collapse used to drop it on its config tile, free to take");
        world.Run(60);
        var chef = world.State.Npcs.Single(n => n.Id == "chef");
        Vec2.Distance(key.Position, chef.Position).Should().BeLessThan(0.01f, "a pocketed item travels with its owner");
    }

    [Fact]
    public void CabinetBentOpenDuringTheStep_IsLockedAgain_ButPropsChangedInEarlierStepsStayChanged()
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig);
        var lamp = world.State.Props.Single(p => p.Id == "lamp_west");
        lamp.Bent = true; // bent during step 1
        world.State.Player.Position = new Vec2(9.5f, 9.5f);
        world.Tick();
        world.Enqueue(new InteractCommand());
        world.Tick();
        world.Context.CurrentStep.Id.Should().Be("find_briefcase");
        var cabinet = world.State.Props.Single(p => p.Id == "kitchen_cabinet");
        cabinet.Bent = true;
        cabinet.Unlocked = true;

        ForceCollapse(world, events);

        cabinet.Unlocked.Should().BeFalse("a cabinet bent open in the step the dream collapsed in is locked again");
        cabinet.Bent.Should().BeFalse();
        lamp.Bent.Should().BeTrue("the rewind goes back to the start of the step, not of the level");
    }

    [Fact]
    public void ItemTakenFromTheGroundDuringTheStep_LiesWhereItWasWhenTheStepBegan()
    {
        var (world, events) = InBriefcaseStep();
        var cake = world.State.Items.Single(i => i.Id == "cake");
        var lay = cake.Position;
        PickThePocket(world, "cake");

        ForceCollapse(world, events);

        world.State.Player.Inventory.Should().NotContain("cake");
        cake.OnGround.Should().BeTrue();
        cake.Position.Should().Be(lay);
    }

    [Fact]
    public void TheTownCalmsDown_ButKeepsResidualSuspicionAndItsWariness()
    {
        var (world, events) = InBriefcaseStep();
        var npcs = world.State.Npcs;
        var residual = world.Config.Balance.Tension.CollapseResidualSuspicion;
        foreach (var n in npcs) n.Suspicion = 0;
        npcs[0].Suspicion = 1f;
        npcs[1].Suspicion = 0.15f;
        npcs[2].Wariness = 3f;
        world.State.Dream.AttackPressure = 100;

        world.Tick();

        events.OfType<DreamCollapsed>().Should().ContainSingle();
        npcs[0].Suspicion.Should().Be(residual);
        npcs[0].Mood.Should().Be(NpcMood.Uneasy, "residual suspicion at or above uneasyEnter brings them back Uneasy");
        npcs[1].Suspicion.Should().BeLessThanOrEqualTo(0.15f, "nobody gains suspicion from a collapse");
        npcs[1].Mood.Should().Be(NpcMood.Friendly);
        npcs[2].Wariness.Should().BeGreaterThan(2.9f, "wariness survives, so the next strange act escalates faster");
        world.State.Dream.IsHostile.Should().BeFalse("the chase ends");
    }

    [Fact]
    public void StepStartSnapshot_SurvivesSaveAndLoad()
    {
        var (world, _) = InBriefcaseStep();
        PickThePocket(world, "kitchen_key");
        world.State.Props.Single(p => p.Id == "kitchen_cabinet").Unlocked = true;
        var events = new List<IWorldEvent>();
        var bus = new EventBus();
        bus.Subscribe(events.Add);
        var loaded = new World(world.Config, WorldStateSerializer.Deserialize(WorldStateSerializer.Serialize(world.State)),
            new SplitMix64Random(0), bus, objectives: TestWorlds.Objectives);

        ForceCollapse(loaded, events);

        loaded.State.Items.Single(i => i.Id == "kitchen_key").CarriedBy.Should().Be("chef");
        loaded.State.Props.Single(p => p.Id == "kitchen_cabinet").Unlocked.Should().BeFalse();
    }
}
