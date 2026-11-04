using Wdid.Core.Commands;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

public sealed class MissionSystemTests
{
    private static void TeleportAndInteract(World world, float x, float y)
    {
        world.State.Player.Position = new Vec2(x, y);
        world.Tick();
        world.Enqueue(new InteractCommand());
        world.Tick();
    }

    [Fact]
    public void TheBriefcase_CanBeCompletedStepByStep()
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig);

        TeleportAndInteract(world, 9.5f, 9.5f); // order at the counter
        world.State.Player.Inventory.Should().Contain("coffee");
        world.Context.CurrentStep.Id.Should().Be("find_briefcase");

        TeleportAndInteract(world, 17.5f, 3.5f); // grab the briefcase
        world.Context.CurrentStep.Id.Should().Be("leave_quietly");
        world.State.Log.Query(new() { ActionType = ActionTypes.TakeItem }).Single().Get("theftScore").Should().Be("0.8");

        world.State.Player.Position = new Vec2(8.5f, 14.5f); // out on the street
        world.Tick();
        world.Context.CurrentStep.Id.Should().Be("catch_train");
        world.State.Mission.TrainPresent.Should().BeTrue();

        world.State.Player.Position = new Vec2(37.5f, 2.6f); // on the train
        world.Tick();
        world.Context.CurrentStep.Id.Should().Be("hand_over");

        world.Enqueue(new InteractCommand());
        world.Tick();
        world.State.Mission.Completed.Should().BeTrue();
        world.State.Player.Inventory.Should().NotContain("briefcase");
        events.OfType<MissionStepCompleted>().Select(e => e.StepId).Should()
            .Equal("order_coffee", "find_briefcase", "leave_quietly", "catch_train", "hand_over");
        events.OfType<MissionCompleted>().Should().ContainSingle();
    }

    [Fact]
    public void EachStepUsesItsConfiguredCheckpoint_AndRemembersTheInventory()
    {
        var (world, _) = TestWorlds.Create(TestWorlds.DefaultConfig);

        TeleportAndInteract(world, 9.5f, 9.5f);

        var step = world.Config.Mission.Steps[1];
        world.State.Mission.Checkpoint.Should().Be(new GridPos(step.CheckpointX, step.CheckpointY).Center);
        world.State.Mission.CheckpointInventory.Should().Contain("coffee");
    }

    [Fact]
    public void Checkpoints_AreNeverInsideTheKitchen()
    {
        var map = new Wdid.Core.Map.WorldMap(TestWorlds.DefaultConfig.Level);
        foreach (var step in TestWorlds.DefaultConfig.Mission.Steps)
            map.ZoneHasTag(map.TileAt(new GridPos(step.CheckpointX, step.CheckpointY)).ZoneId, WellKnownTags.Restricted)
                .Should().BeFalse(step.Id);
    }

    [Fact]
    public void BriefcaseTakenEarly_CompletesFindStepImmediately()
    {
        var (world, _) = TestWorlds.Create(TestWorlds.DefaultConfig);

        TeleportAndInteract(world, 17.5f, 3.5f);
        world.Context.CurrentStep.Id.Should().Be("order_coffee");
        TeleportAndInteract(world, 9.5f, 9.5f);

        world.Context.CurrentStep.Id.Should().Be("leave_quietly");
    }

    [Fact]
    public void MissedTrain_LeavesAndAnotherArrives_TimeIsTheOnlyCost()
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig);
        TeleportAndInteract(world, 9.5f, 9.5f);
        TeleportAndInteract(world, 17.5f, 3.5f);
        world.State.Player.Position = new Vec2(8.5f, 14.5f);
        world.Tick();
        world.Context.CurrentStep.Id.Should().Be("catch_train");

        world.Run((int)(76 / world.TickSeconds));
        events.OfType<TrainDeparted>().Should().ContainSingle();
        world.State.Mission.TrainPresent.Should().BeFalse();

        world.Run((int)(26 / world.TickSeconds));
        world.State.Mission.TrainPresent.Should().BeTrue();
        world.Context.CurrentStep.Id.Should().Be("catch_train");
        world.State.Player.Inventory.Should().Contain("briefcase");
    }

    [Fact]
    public void Bend_TogglesPropAndIsRecorded()
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig);
        world.State.Player.Position = new Vec2(12.5f, 15.5f);
        world.Enqueue(new BendCommand());

        world.Tick();

        world.State.Props.Single(p => p.Id == "lamp_west").Bent.Should().BeTrue();
        events.OfType<PropBent>().Should().ContainSingle();
        world.State.Log.Query(new() { ActionType = ActionTypes.Bend }).Should().ContainSingle();
    }
}
