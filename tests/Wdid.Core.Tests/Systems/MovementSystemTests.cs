using Wdid.Core.Commands;
using Wdid.Core.Geometry;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

public sealed class MovementSystemTests
{
    private static readonly string[] Room =
    {
        "##########",
        "#........#",
        "#...T....#",
        "#...=....#",
        "#..www...#",
        "##########",
    };

    [Fact]
    public void Walking_MovesAtWalkSpeed_AndStopsAtWalls()
    {
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(Room, 1, 1));
        world.Enqueue(new MoveCommand(new Vec2(1, 0)));

        world.Run(20); // 1 s
        world.State.Player.Position.X.Should().BeApproximately(1.5f + 3f, 0.05f);

        world.Run(100);
        world.State.Player.Position.X.Should().BeApproximately(9f - 0.3f, 0.06f, "the player stops at the east wall");
        world.State.Player.Running.Should().BeFalse();
    }

    [Fact]
    public void Running_IsFasterAndFlagged_AndRecordsRunSamples()
    {
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(Room, 1, 1));
        world.Enqueue(new RunCommand(true));
        world.Enqueue(new MoveCommand(new Vec2(1, 0)));

        world.Run(10);

        world.State.Player.Position.X.Should().BeApproximately(1.5f + 3f, 0.05f);
        world.State.Player.Running.Should().BeTrue();
        world.State.Log.Query(new() { ActionType = ActionTypes.Run }).Should().NotBeEmpty();
    }

    [Fact]
    public void Tables_BlockWalking()
    {
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(Room, 4, 1));
        world.Enqueue(new MoveCommand(new Vec2(0, 1)));

        world.Run(40);

        world.State.Player.Position.Y.Should().BeApproximately(2f - 0.3f, 0.06f);
    }

    [Fact]
    public void JumpOntoTable_ElevatesPlayer_AndIsRecorded()
    {
        var rows = new[] { "#######", "#.....#", "#.....#", "#..T..#", "#.....#", "#######" };
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 3, 1));
        world.State.Player.Facing = new Vec2(0, 1);
        world.Enqueue(new JumpCommand());

        world.Run(20);

        var p = world.State.Player;
        p.Elevated.Should().BeTrue();
        world.Map.TileAt(p.Position).Kind.Should().Be("furniture");
        world.State.Log.Query(new() { ActionType = ActionTypes.Jump }).Should().ContainSingle()
            .Which.HasTag(WellKnownTags.OntoFurniture).Should().BeTrue();

        world.Run(20);
        world.State.Log.Query(new() { ActionType = ActionTypes.OnFurniture }).Should().NotBeEmpty("standing on a table is sampled");

        world.Enqueue(new MoveCommand(new Vec2(0, 1)));
        world.Run(20);
        p.Elevated.Should().BeFalse("walking off the table lands on the floor");
    }

    [Fact]
    public void JumpOverBarrier_IsTagged_AndWaterIsNeverJumpable()
    {
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(Room, 6, 2));
        world.State.Player.Facing = new Vec2(0, 1);
        world.State.Player.Position = new Vec2(4.5f, 2.6f);
        world.State.Player.Elevated = true; // standing on the table edge, facing the barrier then water
        world.Enqueue(new JumpCommand());

        world.Run(20);

        var jump = world.State.Log.Query(new() { ActionType = ActionTypes.Jump }).Single();
        jump.HasTag(WellKnownTags.OverBarrier).Should().BeTrue();
        world.Map.TileAt(world.State.Player.Position).Kind.Should().NotBe("water");
    }

    [Fact]
    public void Autopilot_FollowsPathToTile()
    {
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(Room, 1, 1));
        world.Enqueue(new MoveToCommand(8, 4, false));

        world.Run(200);

        GridPos.FromWorld(world.State.Player.Position).Should().Be(new GridPos(8, 4));
        world.State.Player.AutoPath.Should().BeNull();
    }

    [Fact]
    public void EnteringAZone_IsRecorded()
    {
        var rows = new[] { "######", "#..kk#", "######" };
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 1, 1));
        world.Enqueue(new MoveCommand(new Vec2(1, 0)));

        world.Run(30);

        world.State.Log.Query(new() { ActionType = ActionTypes.EnterZone, ZoneId = "kitchen" }).Should().ContainSingle();
        world.State.Log.Query(new() { ActionType = ActionTypes.InZone, ZoneId = "kitchen" }).Should().NotBeEmpty();
    }

    [Fact]
    public void StaringAtAnNpc_BecomesLingering_ButBeingPassedByDoesNot()
    {
        var rows = new[] { "#######", "#.....#", "#######" };
        var config = TestWorlds.Custom(rows, 1, 1, npcs: new[] { TestWorlds.Npc("n", 2, 1) });
        var (world, _) = TestWorlds.Create(config);
        world.State.Player.Facing = new Vec2(-1, 0); // looking away
        world.Run(120);
        world.State.Log.Query(new() { ActionType = ActionTypes.Linger }).Should().BeEmpty();

        world.State.Player.Facing = new Vec2(1, 0); // staring
        world.Run(120);
        world.State.Log.Query(new() { ActionType = ActionTypes.Linger }).Should().NotBeEmpty();
    }
}
