using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

public sealed class CollisionTests
{
    private static float Contact(World w) => w.Config.Balance.Player.Radius + w.Config.Balance.Collision.NpcRadius;

    /// <summary>Smallest distance between any two bodies minus the distance they must keep (negative = overlap).</summary>
    public static float WorstClearance(World w)
    {
        var npcR = w.Config.Balance.Collision.NpcRadius;
        var worst = float.PositiveInfinity;
        var npcs = w.State.Npcs;
        for (var i = 0; i < npcs.Count; i++)
        {
            worst = MathF.Min(worst, Vec2.Distance(npcs[i].Position, w.State.Player.Position) - (npcR + w.Config.Balance.Player.Radius));
            for (var j = i + 1; j < npcs.Count; j++)
                worst = MathF.Min(worst, Vec2.Distance(npcs[i].Position, npcs[j].Position) - (2 * npcR));
        }

        return worst;
    }

    [Fact]
    public void Player_CannotWalkThroughAnNpc()
    {
        var rows = new[] { "#########", "#.......#", "#########" };
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 1, 1, npcs: new[] { TestWorlds.Npc("n", 4, 1) }));
        world.Enqueue(new MoveCommand(new Vec2(1, 0)));

        world.Run(80);

        var npc = world.State.Npcs[0];
        world.State.Player.Position.X.Should().BeLessThan(npc.Position.X);
        Vec2.Distance(world.State.Player.Position, npc.Position).Should().BeApproximately(Contact(world), 0.06f);
    }

    [Fact]
    public void Npc_CannotWalkThroughThePlayer()
    {
        var rows = new[] { "#########", "#.......#", "#########" };
        var walker = TestWorlds.Npc("n", 6, 1, wait: 0.1f, extraStops: (1, 1));
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 3, 1, npcs: new[] { walker }));

        for (var t = 0; t < 200; t++)
        {
            world.Tick();
            WorstClearance(world).Should().BeGreaterThan(-1e-3f);
        }

        world.State.Npcs[0].Position.X.Should().BeGreaterThan(world.State.Player.Position.X, "a 1-wide corridor cannot be passed");
    }

    [Fact]
    public void TwoNpcs_PassEachOtherInARoom_WithoutOverlapping()
    {
        var rows = new[] { "##########", "#........#", "#........#", "#........#", "##########" };
        var a = TestWorlds.Npc("a", 1, 2, wait: 0.1f, extraStops: (8, 2));
        var b = TestWorlds.Npc("b", 8, 2, wait: 0.1f, extraStops: (1, 2));
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 1, 1, npcs: new[] { a, b }));
        var reached = new HashSet<string>();

        for (var t = 0; t < 400; t++)
        {
            world.Tick();
            WorstClearance(world).Should().BeGreaterThan(-1e-3f);
            if (GridPos.FromWorld(world.State.Npcs[0].Position) == new GridPos(8, 2)) reached.Add("a");
            if (GridPos.FromWorld(world.State.Npcs[1].Position) == new GridPos(1, 2)) reached.Add("b");
        }

        reached.Should().BeEquivalentTo("a", "b");
    }

    [Fact]
    public void CalmNpc_GivesWayToThePlayerInAOneTileDoor()
    {
        var rows = new[]
        {
            "#########",
            "#...#...#",
            "#.......#",
            "#...#...#",
            "#########",
        };
        var npc = TestWorlds.Npc("n", 6, 2, wait: 0.1f, extraStops: (1, 2));
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 2, 2, npcs: new[] { npc }));
        world.Enqueue(new MoveToCommand(7, 2, false));
        var playerArrived = false;

        for (var t = 0; t < 600 && !playerArrived; t++)
        {
            world.Tick();
            WorstClearance(world).Should().BeGreaterThan(-1e-3f);
            playerArrived = GridPos.FromWorld(world.State.Player.Position) == new GridPos(7, 2);
        }

        playerArrived.Should().BeTrue("the NPC steps aside so the player gets through the door");
    }

    [Fact]
    public void HostileNpcs_BlockAutopilotRoutes_FriendlyOnesDoNot()
    {
        var rows = new[]
        {
            "#########",
            "#.......#",
            "#.#####.#",
            "#.......#",
            "#########",
        };
        List<GridPos>? PlanWith(NpcMood mood)
        {
            var (world, _) = TestWorlds.Create(TestWorlds.Custom(rows, 1, 1, npcs: new[] { TestWorlds.Npc("n", 4, 1) }));
            var npc = world.State.Npcs[0];
            npc.Suspicion = mood == NpcMood.Hostile ? 1f : 0f;
            if (mood != NpcMood.Friendly) NpcBehaviourSystem.ChangeMood(world.Context, npc, mood);
            return PlayerPathing.Plan(world.Context, new GridPos(7, 1), avoidEveryone: false);
        }

        PlanWith(NpcMood.Friendly)!.Should().Contain(new GridPos(4, 1), "the short way along the top row");
        PlanWith(NpcMood.Hostile)!.Should().NotContain(new GridPos(4, 1)).And.Contain(p => p.Y == 3, "around the bottom");
    }

    [Fact]
    public void Respawn_NeverDropsThePlayerOntoSomeone()
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig);
        var checkpoint = world.State.Mission.Checkpoint;
        world.State.Npcs[0].Position = checkpoint;
        world.State.Player.Position = new Vec2(30.5f, 15.5f);
        world.State.Dream.AttackPressure = 200;

        world.Tick();

        events.OfType<DreamCollapsed>().Should().ContainSingle();
        Vec2.Distance(world.State.Player.Position, world.State.Npcs[0].Position).Should().BeGreaterThanOrEqualTo(Contact(world) - 1e-3f);
        Vec2.Distance(world.State.Player.Position, checkpoint).Should().BeLessThan(2f, "as close to the checkpoint as possible");
    }

    [Fact]
    public void Hiding_IsRefusedWhileSomeoneStandsInTheSpot()
    {
        var rows = new[] { "#######", "#.....#", "#######" };
        var spot = new HidingSpotConfig { Id = "bush", Kind = "bush", X = 3, Y = 1, HideAnomaly = 0 };
        var (world, events) = TestWorlds.Create(TestWorlds.Custom(rows, 2, 1, npcs: new[] { TestWorlds.Npc("n", 3, 1) }, spots: new[] { spot }));
        world.State.Npcs[0].Facing = new Vec2(1, 0);

        world.Enqueue(new HideCommand());
        world.Tick();

        world.State.Player.Hidden.Should().BeFalse();
        events.OfType<HideRefused>().Should().ContainSingle().Which.Reason.Should().Contain("in the way");
    }

    [Theory]
    [InlineData("scripts/chaotic.json", 4UL)]
    [InlineData("godot/Tests/smoke_script.json", 7UL)]
    public void BodiesNeverOverlap_DuringScriptedRuns(string script, ulong seed)
    {
        var (world, _) = TestWorlds.Create(TestWorlds.DefaultConfig, seed);
        var runner = new ScriptRunner(world, CommandScript.Load(RepoPaths.File(script.Split('/'))));
        var worst = float.PositiveInfinity;
        while (!runner.Finished && !world.State.Mission.Completed)
        {
            runner.BeforeTick();
            world.Tick();
            worst = MathF.Min(worst, WorstClearance(world));
        }

        runner.ShouldHaveNoRequiredTimeouts();
        worst.Should().BeGreaterThan(-1e-3f);
    }

    [Fact]
    public void BodiesNeverOverlap_AndThePlayerIsNeverInsideABlockedTile_UnderRandomCommandsFor10000Ticks()
    {
        var world = World.CreateNew(TestWorlds.DefaultConfig, 42);
        var script = Simulation.DeterminismTests.ChaoticScript(10_000);
        var mover = new Wdid.Core.Systems.BodyMover(world.Map);
        var radius = world.Config.Balance.Player.Radius;
        var worst = float.PositiveInfinity;
        for (var t = 0; t < 10_000; t++)
        {
            if (script.TryGetValue(t, out var cs)) foreach (var c in cs) world.Enqueue(c);
            world.Tick();
            worst = MathF.Min(worst, WorstClearance(world));
            var p = world.State.Player;
            var tile = world.Map.TileAt(p.Position);
            if (!tile.Walkable)
                (tile.Jumpable && (p.Elevated || p.IsJumping)).Should().BeTrue($"tick {t}: player in a {tile.Kind} tile");
            mover.Overlaps(p.Position, radius, x => !x.Walkable && !x.Jumpable).Should().BeFalse($"tick {t}: player inside something solid");
        }

        worst.Should().BeGreaterThan(-1e-3f);
    }
}
