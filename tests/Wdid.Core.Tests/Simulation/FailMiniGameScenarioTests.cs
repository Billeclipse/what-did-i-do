using Wdid.Core.Events;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Simulation;

/// <summary>
/// <c>scripts/fail-minigame.json</c> end to end, on every swept seed: a player spotted running in the café hides in the
/// restroom, fails one calm-down game on purpose and wins the next. Failing must cost only time (no suspicion, tension or
/// pressure penalty, no collapse); the win must calm the town.
/// </summary>
public sealed class FailMiniGameScenarioTests
{
    private static readonly string ScriptPath = RepoPaths.File("scripts", "fail-minigame.json");

    [Theory]
    [MemberData(nameof(ScriptedRunTests.SweptSeeds), MemberType = typeof(ScriptedRunTests))]
    public void FailingTheFirstGame_CostsOnlyTime(ulong seed)
    {
        // A plays the script and fumbles the game; B is the identical run that just stays hidden with the game untouched.
        var (a, aEvents) = TestWorlds.Create(TestWorlds.DefaultConfig, seed);
        var (b, _) = TestWorlds.Create(TestWorlds.DefaultConfig, seed);
        var runA = new ScriptRunner(a, CommandScript.Load(ScriptPath));
        var runB = new ScriptRunner(b, CommandScript.Load(ScriptPath));
        while (!aEvents.OfType<MiniGameStarted>().Any())
        {
            runA.Finished.Should().BeFalse($"a mini-game should start once the spotted player hides:{Environment.NewLine}{runA.Report}");
            runA.BeforeTick(); a.Tick();
            runB.BeforeTick(); b.Tick();
        }

        b.State.MiniGames.ActiveGameId.Should().Be(a.State.MiniGames.ActiveGameId);
        a.State.Npcs.Should().Contain(n => n.Mood != NpcMood.Friendly, "the player was spotted before hiding");

        while (!aEvents.OfType<MiniGameFailed>().Any())
        {
            runA.Finished.Should().BeFalse(runA.Report);
            runA.BeforeTick(); a.Tick();
            b.Tick();
        }

        a.State.MiniGames.Failed.Should().Be(1);
        a.State.MiniGames.Won.Should().Be(0);
        a.State.Dream.Collapses.Should().Be(0);
        Snapshot(a.State).Should().Be(Snapshot(b.State),
            "suspicion, moods, tension, attack pressure, the player and the mission must be exactly what idling would have produced");
    }

    [Theory]
    [MemberData(nameof(ScriptedRunTests.SweptSeeds), MemberType = typeof(ScriptedRunTests))]
    public void WinningTheNextGame_CalmsTheTown(ulong seed)
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig, seed);
        var runner = new ScriptRunner(world, CommandScript.Load(ScriptPath));
        float[]? suspicionBeforeWin = null;
        float[]? suspicionAfterWin = null;
        string[] unsettledAtWin = Array.Empty<string>();
        var winTime = 0.0;
        while (!runner.Finished)
        {
            var suspicion = world.State.Npcs.Select(n => n.Suspicion).ToArray();
            var unsettled = world.State.Npcs.Where(n => n.Mood != NpcMood.Friendly).Select(n => n.Id).ToArray();
            runner.BeforeTick();
            world.Tick();
            if (suspicionBeforeWin is not null || !world.LastTickEvents.Any(e => e is MiniGameSucceeded)) continue;
            suspicionBeforeWin = suspicion;
            suspicionAfterWin = world.State.Npcs.Select(n => n.Suspicion).ToArray();
            unsettledAtWin = unsettled;
            winTime = world.TimeSeconds;
        }

        runner.ShouldHaveNoRequiredTimeouts();
        events.OfType<AnomalyNoticed>().Should().NotBeEmpty("the player gets spotted first");
        events.OfType<PlayerHidden>().Should().ContainSingle();
        events.OfType<MiniGameFailed>().Should().ContainSingle();
        events.OfType<MiniGameSucceeded>().Should().ContainSingle();
        events.OfType<MiniGameFailed>().Single().Tick.Should().BeLessThan(events.OfType<MiniGameSucceeded>().Single().Tick);
        world.State.Dream.Collapses.Should().Be(0);
        world.State.Dream.HostileEpisodes.Should().Be(0);

        unsettledAtWin.Should().NotBeEmpty("someone must still be unsettled when the game is won, or there is nothing to calm");
        var relief = world.Config.Balance.Calming.SuspicionReliefPerSuccess;
        suspicionAfterWin!.Zip(suspicionBeforeWin!).Should().OnlyContain(p => p.First <= MathF.Max(0, p.Second - relief) + 0.02f,
            "a win takes the configured relief off everyone's suspicion");
        world.State.Npcs.Should().OnlyContain(n => n.Mood == NpcMood.Friendly, "the unsettled NPCs calm down after the win");
        (world.TimeSeconds - winTime).Should().BeLessThan(15, "calming after a win is quick");
    }

    private static string Snapshot(WorldState s) => WorldStateSerializer.Serialize(new WorldState
    {
        Tick = s.Tick, RngState = s.RngState, Player = s.Player, Npcs = s.Npcs, Items = s.Items, Props = s.Props,
        Mission = s.Mission, Dream = s.Dream,
    });
}
