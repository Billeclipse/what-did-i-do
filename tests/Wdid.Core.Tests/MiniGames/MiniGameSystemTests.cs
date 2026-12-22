using Wdid.Core.Commands;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.MiniGames;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.MiniGames;

public sealed class MiniGameSystemTests
{
    private static readonly string[] Rows =
    {
        "##############",
        "#.......#....#",
        "#.......#....#",
        "#............#",
        "##############",
    };

    /// <summary>A hidden player and an unsettled town: two hostile NPCs far away, one searching, one uneasy.</summary>
    private static (World World, List<IWorldEvent> Events) HiddenWithAngryTown(ulong seed = 3)
    {
        var npcs = new[]
        {
            TestWorlds.Npc("a", 1, 1), TestWorlds.Npc("b", 2, 1), TestWorlds.Npc("c", 3, 1), TestWorlds.Npc("d", 4, 1),
        };
        var spot = new Wdid.Core.Config.HidingSpotConfig { Id = "bush", Kind = "bush", X = 12, Y = 1, HideAnomaly = 0.35 };
        var (world, events) = TestWorlds.Create(TestWorlds.Custom(Rows, 12, 2, npcs: npcs, spots: new[] { spot }), seed);
        foreach (var n in world.State.Npcs) n.Facing = new Vec2(-1, 0); // nobody sees the player hide
        world.Enqueue(new HideCommand());
        world.Tick();
        var ctx = world.Context;
        var s = world.State.Npcs;
        s[0].Suspicion = 1f; NpcBehaviourSystem.ChangeMood(ctx, s[0], NpcMood.Hostile);
        s[1].Suspicion = 0.9f; NpcBehaviourSystem.ChangeMood(ctx, s[1], NpcMood.Hostile);
        s[2].Suspicion = 0.8f; NpcBehaviourSystem.ChangeMood(ctx, s[2], NpcMood.Searching);
        s[3].Suspicion = 0.3f; NpcBehaviourSystem.ChangeMood(ctx, s[3], NpcMood.Uneasy);
        foreach (var n in s) n.LastKnownPlayerPosition = new Vec2(1.5f, 3.5f); // they look in the wrong place
        world.State.Player.Hidden.Should().BeTrue();
        return (world, events);
    }

    private static void RunUntil(World world, Func<bool> condition, string? autoPlay, int maxTicks = 4000)
    {
        for (var t = 0; t < maxTicks && !condition(); t++)
        {
            if (autoPlay is not null && world.ActiveMiniGame?.SuggestInput(autoPlay == "win") is { } input)
                world.Enqueue(new MiniGameInputCommand(input));
            world.Tick();
        }

        condition().Should().BeTrue();
    }

    [Fact]
    public void HidingWithAnUnsettledDream_StartsAMiniGame()
    {
        var (world, events) = HiddenWithAngryTown();

        RunUntil(world, () => world.State.MiniGames.ActiveGameId is not null, null, 100);

        events.OfType<MiniGameStarted>().Should().ContainSingle();
    }

    [Fact]
    public void NothingToCalm_NoMiniGame()
    {
        var spot = new Wdid.Core.Config.HidingSpotConfig { Id = "bush", Kind = "bush", X = 2, Y = 1, HideAnomaly = 0 };
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(Rows, 2, 1, spots: new[] { spot }));
        world.Enqueue(new HideCommand());

        world.Run(200);

        world.State.Player.Hidden.Should().BeTrue();
        world.State.MiniGames.ActiveGameId.Should().BeNull();
    }

    [Fact]
    public void FailingAMiniGame_ChangesNothingButTimeAndTheCounter()
    {
        // Two identical worlds: in A the player fails the mini-game, in B they just wait for the same number of ticks.
        var (a, aEvents) = HiddenWithAngryTown();
        var (b, _) = HiddenWithAngryTown();
        RunUntil(a, () => a.State.MiniGames.ActiveGameId is not null, null);
        RunUntil(b, () => b.State.MiniGames.ActiveGameId is not null, null);
        var failedBefore = a.State.MiniGames.Failed;

        RunUntil(a, () => aEvents.OfType<MiniGameFailed>().Any(), "lose");
        var ticks = a.State.Tick - b.State.Tick;
        b.Run((int)ticks);

        a.State.MiniGames.Failed.Should().Be(failedBefore + 1);
        a.State.MiniGames.Won.Should().Be(0);
        string Snapshot(WorldState s) => WorldStateSerializer.Serialize(new WorldState
        {
            Tick = s.Tick, RngState = s.RngState, Player = s.Player, Npcs = s.Npcs, Items = s.Items, Props = s.Props,
            Mission = s.Mission, Dream = s.Dream,
        });
        Snapshot(a.State).Should().Be(Snapshot(b.State),
            "NPC suspicion/states, tension, the player, items and mission must be exactly what idling would have produced");
    }

    [Fact]
    public void FailedGame_IsNeverRepeatedImmediately_AndAnotherOneStarts()
    {
        var (world, events) = HiddenWithAngryTown();
        for (var i = 0; i < 6; i++)
        {
            var failures = events.OfType<MiniGameFailed>().Count();
            RunUntil(world, () => events.OfType<MiniGameFailed>().Count() > failures, "lose");
        }

        var started = events.OfType<MiniGameStarted>().Select(e => e.GameId).ToList();
        started.Should().HaveCountGreaterThanOrEqualTo(6);
        for (var i = 1; i < started.Count; i++) started[i].Should().NotBe(started[i - 1]);
        world.State.Player.Hidden.Should().BeTrue("failing never throws the player out of hiding");
    }

    [Fact]
    public void Success_LowersSuspicionAndTension()
    {
        var (world, events) = HiddenWithAngryTown();
        RunUntil(world, () => world.State.MiniGames.ActiveGameId is not null, null);
        var before = Array.Empty<float>();
        var tensionBefore = 0f;
        while (!events.OfType<MiniGameSucceeded>().Any())
        {
            before = world.State.Npcs.Select(n => n.Suspicion).ToArray();
            tensionBefore = world.State.Dream.Tension;
            if (world.ActiveMiniGame?.SuggestInput(true) is { } input) world.Enqueue(new MiniGameInputCommand(input));
            world.Tick();
        }

        world.Tick();

        var relief = world.Config.Balance.Calming.SuspicionReliefPerSuccess;
        world.State.Npcs.Select(n => n.Suspicion).Zip(before).Should().OnlyContain(p => p.First <= Math.Max(0, p.Second - relief) + 0.02f);
        world.State.Dream.Tension.Should().BeLessThan(tensionBefore);
        world.State.Npcs.Should().NotContain(n => n.Mood == NpcMood.Hostile, "the first success stops the chase");
    }

    [Fact]
    public void EnoughSuccesses_ReturnEveryoneToFriendly()
    {
        var (world, events) = HiddenWithAngryTown();

        RunUntil(world, () => world.State.Npcs.All(n => n.Mood == NpcMood.Friendly), "win", 8000);

        events.OfType<MiniGameSucceeded>().Should().NotBeEmpty();
        world.State.Npcs.Should().OnlyContain(n => n.Suspicion < world.Config.Balance.States.FriendlyBelow);
        world.State.Dream.IsHostile.Should().BeFalse();
        events.OfType<DreamCalmed>().Should().ContainSingle();
    }

    [Fact]
    public void LeavingTheHidingSpot_AbortsTheGame_WithoutCountingAFailure()
    {
        var (world, events) = HiddenWithAngryTown();
        RunUntil(world, () => world.State.MiniGames.ActiveGameId is not null, null);

        world.Enqueue(new HideCommand());
        world.Tick();

        world.State.Player.Hidden.Should().BeFalse();
        world.State.MiniGames.ActiveGameId.Should().BeNull();
        world.State.MiniGames.Failed.Should().Be(0);
        events.OfType<MiniGameFailed>().Should().BeEmpty();
    }

    [Fact]
    public void ActiveMiniGame_SurvivesWorldSerialization()
    {
        var (world, _) = HiddenWithAngryTown();
        RunUntil(world, () => world.State.MiniGames.ActiveGameId is not null, null);
        world.Run(5);

        var restored = WorldStateSerializer.Deserialize(WorldStateSerializer.Serialize(world.State));

        restored.MiniGames.ActiveGameState.Should().Be(world.State.MiniGames.ActiveGameState);
    }
}
