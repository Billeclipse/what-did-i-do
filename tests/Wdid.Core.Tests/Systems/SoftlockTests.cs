using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Map;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

/// <summary>Situations from the code review that used to leave an NPC or the player stuck for good.</summary>
public sealed class SoftlockTests
{
    private static readonly HidingSpotConfig Bush = new() { Id = "bush", Kind = "bush", X = 6, Y = 2, HideAnomaly = 0 };

    private static (World World, List<IWorldEvent> Events) SearcherAndHiddenPlayer(float checkChance)
    {
        var rows = new[] { "##########", "#........#", "#........#", "#........#", "##########" };
        var config = TestWorlds.Custom(rows, 6, 2, npcs: new[] { TestWorlds.Npc("n", 1, 1) }, spots: new[] { Bush },
            balance: b => b with { States = b.States with { SearchCheckChance = checkChance } });
        var (world, events) = TestWorlds.Create(config);
        world.State.Npcs[0].Facing = new Vec2(-1, 0);
        world.Enqueue(new HideCommand());
        world.Tick();
        world.State.Player.Hidden.Should().BeTrue();
        var npc = world.State.Npcs[0];
        npc.Suspicion = 0.95f;
        npc.LastKnownPlayerPosition = new GridPos(Bush.X, Bush.Y).Center; // they saw you dive into this very bush
        NpcBehaviourSystem.ChangeMood(world.Context, npc, NpcMood.Searching);
        return (world, events);
    }

    [Fact]
    public void Searcher_WhoseLastKnownPositionIsTheSpotItself_ChecksItAndFindsThePlayer()
    {
        var (world, events) = SearcherAndHiddenPlayer(checkChance: 1f);

        world.Run(200);

        events.OfType<PlayerLeftHiding>().Should().ContainSingle().Which.Forced.Should().BeTrue();
        world.State.Npcs[0].Mood.Should().Be(NpcMood.Hostile);
    }

    [Fact]
    public void Searcher_WhoMissesTheChanceRoll_DoesNotPushAgainstTheSpotForever()
    {
        var (world, events) = SearcherAndHiddenPlayer(checkChance: 0f);
        var npc = world.State.Npcs[0];

        world.Run(100);

        npc.SearchPrepared.Should().BeTrue("bumping into the hidden player counts as having arrived");
        npc.SearchQueue.Should().BeEmpty();
        npc.InspectingSpotId.Should().BeNull();
        events.OfType<PlayerLeftHiding>().Should().BeEmpty();
        CollisionTests.WorstClearance(world).Should().BeGreaterThan(-1e-3f);
    }

    [Fact]
    public void HostileNpc_ReachesAndPushesAPlayerStandingOnATable()
    {
        var rows = new[] { "#########", "#.......#", "#...T...#", "#.......#", "#########" };
        var (world, events) = TestWorlds.Create(TestWorlds.Custom(rows, 1, 1, npcs: new[] { TestWorlds.Npc("n", 7, 3) }));
        var p = world.State.Player;
        p.Position = new GridPos(4, 2).Center;
        p.Elevated = true;
        var npc = world.State.Npcs[0];
        npc.Suspicion = 1f;
        npc.Facing = new Vec2(-1, -0.5f);
        NpcBehaviourSystem.ChangeMood(world.Context, npc, NpcMood.Hostile);
        var mover = new BodyMover(world.Map);

        for (var t = 0; t < 200 && !events.OfType<PlayerAttacked>().Any(); t++)
        {
            world.Tick();
            mover.Overlaps(npc.Position, world.Config.Balance.Collision.NpcRadius, tile => !tile.Walkable).Should().BeFalse("NPCs never step into furniture");
        }

        events.OfType<PlayerAttacked>().Should().NotBeEmpty();
    }

    [Fact]
    public void JumpCancelledOverABarrier_LeavesThePlayerStandingOnIt_AbleToWalkOff()
    {
        var rows = new[] { "#######", "#.....#", "#.....#", "#=====#", "#.....#", "#.....#", "#######" };
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 3, 1, npcs: new[] { TestWorlds.Npc("n", 3, 5) }));
        var p = world.State.Player;
        p.Position = new Vec2(3.5f, 2.6f);
        p.Facing = new Vec2(0, 1);
        world.Enqueue(new JumpCommand());
        world.Run(3); // mid-air above the barrier
        p.IsJumping.Should().BeTrue();
        var npc = world.State.Npcs[0];
        npc.Suspicion = 1f;
        NpcBehaviourSystem.ChangeMood(world.Context, npc, NpcMood.Hostile);

        // Cancel the jump the way an attack does.
        p.JumpRemaining = 0;
        PlayerPlacement.Settle(world.Context);

        world.Map.TileAt(p.Position).Walkable.Should().BeFalse("they are above the barrier");
        p.Elevated.Should().BeTrue();
        world.Enqueue(new MoveCommand(new Vec2(0, -1)));
        world.Run(20);
        world.Map.TileAt(p.Position).Walkable.Should().BeTrue("they can walk off it");
    }

    [Fact]
    public void Settle_PullsThePlayerOutOfSolidTiles()
    {
        var rows = new[] { "#######", "#..w..#", "#.....#", "#######" };
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 1, 1));
        world.State.Player.Position = new GridPos(3, 1).Center; // in the water

        PlayerPlacement.Settle(world.Context);

        world.Map.TileAt(world.State.Player.Position).Walkable.Should().BeTrue();
        world.State.Player.Elevated.Should().BeFalse();
        Vec2.Distance(world.State.Player.Position, new GridPos(3, 1).Center).Should().BeLessThanOrEqualTo(1.01f);
    }

    [Fact]
    public void FreeSpotNear_IsTileAware()
    {
        var rows = new[] { "######", "#....#", "######" };
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 1, 1));

        var spot = Bodies.FreeSpotNear(world.Context, new Vec2(2.5f, 0.5f), 0.3f, ActorIds.Player);

        world.Map.TileAt(spot).Walkable.Should().BeTrue();
        new BodyMover(world.Map).Overlaps(spot, 0.3f, t => !t.Walkable).Should().BeFalse();
    }

    private static readonly string[] Door =
    {
        "#########",
        "#...#...#",
        "#.......#",
        "#...#...#",
        "#########",
    };

    [Theory]
    [InlineData(NpcMood.Friendly, true)]
    [InlineData(NpcMood.Uneasy, true)]
    [InlineData(NpcMood.Friendly, false)]
    public void NpcStandingStillInAOneTileDoor_GivesWay(NpcMood mood, bool autopilot)
    {
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(Door, 2, 2, npcs: new[] { TestWorlds.Npc("n", 4, 2, wait: 1000) }));
        var npc = world.State.Npcs[0];
        npc.Facing = new Vec2(0, 1); // not looking at the player, so an uneasy NPC stays merely uneasy
        if (mood != NpcMood.Friendly)
        {
            npc.Suspicion = 0.3f;
            NpcBehaviourSystem.ChangeMood(world.Context, npc, mood);
        }

        world.Enqueue(autopilot ? new MoveToCommand(7, 2, false) : new MoveCommand(new Vec2(1, 0)));
        var through = false;
        for (var t = 0; t < 400 && !through; t++)
        {
            world.Tick();
            CollisionTests.WorstClearance(world).Should().BeGreaterThan(-1e-3f);
            through = world.State.Player.Position.X > 5f;
        }

        through.Should().BeTrue("the NPC steps out of the doorway");
    }

    [Fact]
    public void Kitchen_CannotBeCutOffByASingleBlockedTile()
    {
        var config = TestWorlds.DefaultConfig;
        var map = new WorldMap(config.Level);
        var paths = new GridPathfinder(map);
        var street = new GridPos(10, 15);
        var briefcase = config.Level.Items.Single(i => i.Id == "briefcase");
        var spot = new GridPos(briefcase.X, briefcase.Y).Center;
        var range = config.Balance.Player.InteractRange;
        var standHere = Enumerable.Range(-2, 5).SelectMany(dy => Enumerable.Range(-2, 5).Select(dx => new GridPos(briefcase.X + dx, briefcase.Y + dy)))
            .Where(t => map.IsWalkable(t) && Vec2.Distance(t.Center, spot) <= range).ToList();
        standHere.Should().HaveCountGreaterThan(1, "the cabinet can be opened from more than one tile");

        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            var blocked = new GridPos(x, y);
            if (blocked == street || !map.IsWalkable(blocked)) continue;
            standHere.Where(t => t != blocked)
                .Any(t => paths.FindPath(street, t, p => p != blocked && map.IsWalkable(p)) is not null)
                .Should().BeTrue($"one person standing at {blocked} must not cut the briefcase off");
        }
    }
}
