using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

/// <summary>Every step of "The Briefcase" now tempts or forces something strange; these are the mechanics behind that.</summary>
public sealed class MandatoryMechanicTests
{
    private static NpcConfig Chef(float faceX) => TestWorlds.Npc("chef", 3, 1, wait: 1000) with
    {
        Routine = new[] { new RoutineStepConfig { X = 3, Y = 1, Wait = 1000, Activity = "cook", FaceX = faceX } },
    };

    private static (World World, List<IWorldEvent> Events) WithPocketedKey(float chefFacesX, int playerX)
    {
        var rows = new[] { "#######", "#.....#", "#######" };
        var key = new ItemConfig { Id = "key", Name = "key", X = 3, Y = 1, TheftScore = 0.9, CarriedBy = "chef" };
        return TestWorlds.Create(TestWorlds.Custom(rows, playerX, 1, npcs: new[] { Chef(chefFacesX) }, items: new[] { key }));
    }

    [Fact]
    public void PickpocketingFromBehind_GoesUnnoticed_InFrontItIsSeen()
    {
        var (behind, behindEvents) = WithPocketedKey(chefFacesX: -1, playerX: 4);
        behind.Tick();
        behind.Enqueue(new InteractCommand());
        behind.Tick();
        behind.State.Player.Inventory.Should().Contain("key");
        behindEvents.OfType<AnomalyCommitted>().Should().Contain(a => a.Anomaly.NormId == "theft");
        behindEvents.OfType<AnomalyNoticed>().Should().BeEmpty();

        var (front, frontEvents) = WithPocketedKey(chefFacesX: 1, playerX: 4);
        front.Tick();
        front.Enqueue(new InteractCommand());
        front.Tick();
        frontEvents.OfType<AnomalyNoticed>().Should().Contain(n => n.NpcId == "chef" && n.Anomaly.Reason.Contains("pocket"));
    }

    [Fact]
    public void PocketedItems_TravelWithTheirOwner()
    {
        var rows = new[] { "#######", "#.....#", "#######" };
        var walker = TestWorlds.Npc("chef", 1, 1, wait: 0.1f, extraStops: (5, 1));
        var key = new ItemConfig { Id = "key", Name = "key", X = 1, Y = 1, TheftScore = 0.9, CarriedBy = "chef" };
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 3, 1, npcs: new[] { walker }, items: new[] { key }));
        world.State.Player.Position = new Vec2(3.5f, 1.2f);

        world.Run(60);

        world.State.Items.Single().Position.Should().Be(world.State.Npcs.Single().Position);
    }

    private static readonly string[] Gate =
    {
        "#######",
        "#.....#",
        "###.###",
        "#.....#",
        "#######",
    };

    [Fact]
    public void TicketInspector_CannotBePushedAside_ButStepsAsideAfterTheTicketCheck()
    {
        var guard = TestWorlds.Npc("guard", 3, 2, wait: 1000) with { ChecksTickets = true };
        var (world, events) = TestWorlds.Create(TestWorlds.Custom(Gate, 3, 3, npcs: new[] { guard }));
        world.Enqueue(new MoveCommand(new Vec2(0, -1)));
        world.Run(80);
        world.State.Player.Position.Y.Should().BeGreaterThan(2.5f, "pushing does not get you past the inspector");
        events.OfType<HintShown>().Should().Contain(h => h.Text.Contains("checks tickets"));

        world.Enqueue(new MoveCommand(Vec2.Zero));
        world.Enqueue(new InteractCommand());
        world.Run((int)((world.Config.Balance.States.TicketCheckSeconds + 0.5f) / world.TickSeconds));
        world.Enqueue(new MoveCommand(new Vec2(0, -1)));
        world.Run(60);

        world.State.Player.Position.Y.Should().BeLessThan(2f, "after the ticket check the way is clear");
        world.State.Log.Query(new() { ActionType = ActionTypes.ShowTicket }).Should().ContainSingle();
        CollisionTests.WorstClearance(world).Should().BeGreaterThan(-1e-3f);
    }

    [Fact]
    public void LockedCabinet_WithoutKey_GivesAHint()
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig);
        world.State.Player.Position = new Vec2(17.5f, 2.5f);
        world.Enqueue(new InteractCommand());
        world.Tick();

        world.State.Player.Inventory.Should().NotContain("briefcase");
        events.OfType<HintShown>().Should().ContainSingle().Which.Text.Should().Contain("bend it open");
    }
}
