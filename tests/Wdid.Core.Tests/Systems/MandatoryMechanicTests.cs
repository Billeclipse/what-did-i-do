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
        "#=gg==#",
        "#.....#",
        "#######",
    };

    private static (World World, List<IWorldEvent> Events) GateWithInspector()
    {
        var inspector = TestWorlds.Npc("inspector", 4, 3, wait: 1000) with { ChecksTickets = true };
        var result = TestWorlds.Create(TestWorlds.Custom(Gate, 2, 3, npcs: new[] { inspector }));
        result.World.State.Npcs[0].Facing = new Vec2(-1, -0.5f);
        return result;
    }

    [Fact]
    public void WalkingThroughTheGateWithoutATicket_IsDodgingTheFare()
    {
        var (world, events) = GateWithInspector();
        world.Enqueue(new MoveCommand(new Vec2(0, -1)));
        world.Run(40);

        world.State.Log.Query(new() { ActionType = ActionTypes.DodgeFare }).Should().ContainSingle();
        events.OfType<AnomalyNoticed>().Should().Contain(n => n.NpcId == "inspector" && n.Anomaly.ActionType == ActionTypes.DodgeFare);
    }

    [Fact]
    public void OnePassageThroughTheGates_IsOneFareDodge_EvenAcrossTwoGateTiles()
    {
        // Playtest 2: the careful run slipped through diagonally, touched both gate tiles and was judged twice for one dodge.
        var (world, _) = GateWithInspector();
        int Dodges() => world.State.Log.Query(new() { ActionType = ActionTypes.DodgeFare }).Count();
        void Walk(float dx, float dy, int ticks)
        {
            world.Enqueue(new MoveCommand(new Vec2(dx, dy)));
            world.Run(ticks);
        }

        Walk(0, -1, 8); // into the left gate
        GridPos.FromWorld(world.State.Player.Position).Should().Be(new GridPos(2, 2));
        Dodges().Should().Be(1);

        Walk(1, 0, 6); // sideways into the gate next to it: still the same passage
        GridPos.FromWorld(world.State.Player.Position).Should().Be(new GridPos(3, 2));
        Dodges().Should().Be(1);

        Walk(0, -1, 6); // out on the far side…
        GridPos.FromWorld(world.State.Player.Position).Y.Should().Be(1);
        Walk(0, 1, 6); // …and back in: a second passage
        Dodges().Should().Be(2);
    }

    [Fact]
    public void AfterTheTicketCheck_PassingTheGateIsNormal()
    {
        var (world, events) = GateWithInspector();
        world.State.Player.Position = new Vec2(3.4f, 3.5f);
        world.Enqueue(new InteractCommand());
        world.Run((int)((world.Config.Balance.States.TicketCheckSeconds + 0.3f) / world.TickSeconds));
        world.State.Player.TicketChecked.Should().BeTrue();
        events.OfType<HintShown>().Should().Contain(h => h.Text.Contains("Ticket checked"));

        world.State.Player.Position = new Vec2(2.5f, 3.5f);
        world.Enqueue(new MoveCommand(new Vec2(0, -1)));
        world.Run(40);

        world.State.Player.Position.Y.Should().BeLessThan(2f);
        world.State.Log.Query(new() { ActionType = ActionTypes.DodgeFare }).Should().BeEmpty();
        world.State.Log.Query(new() { ActionType = ActionTypes.ShowTicket }).Should().ContainSingle();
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
