using Wdid.Core.Events;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Simulation;

/// <summary>Runs the repository's scripts headless, so the scenarios behind SimRunner and the Godot smoke test stay valid.</summary>
public sealed class ScriptedRunTests
{
    public static (World World, List<IWorldEvent> Events, ScriptRunner Runner) Run(string path, ulong seed = 7)
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig, seed);
        var runner = new ScriptRunner(world, CommandScript.Load(path));
        while (!runner.Finished && !world.State.Mission.Completed) { runner.BeforeTick(); world.Tick(); }
        return (world, events, runner);
    }

    [Fact]
    public void SmokeScenario_HitsEveryBeat()
    {
        var (world, events, runner) = Run(RepoPaths.File("godot", "Tests", "smoke_script.json"));

        runner.Timeouts.Should().Be(0, string.Join("\n", runner.Messages));
        events.OfType<AnomalyCommitted>().Should().Contain(a => a.Anomaly.NormId == "pace" && a.Anomaly.ZoneId == "cafe");
        events.OfType<AnomalyCommitted>().Should().Contain(a => a.Anomaly.NormId == "private");
        events.OfType<AnomalyNoticed>().Should().NotBeEmpty();
        events.OfType<NpcStateChanged>().Should().Contain(e => e.To != NpcMood.Friendly);
        events.OfType<PlayerHidden>().Should().NotBeEmpty();
        events.OfType<MiniGameSucceeded>().Should().NotBeEmpty();
        events.OfType<MissionCompleted>().Should().ContainSingle();
        world.State.Npcs.Should().OnlyContain(n => n.Mood == NpcMood.Friendly || n.Mood == NpcMood.Calming || n.Mood == NpcMood.Uneasy);
    }

    // Balance targets (plan M7, re-tuned after playtest 1): a careless player turns the café hostile within ~1 minute;
    // a normal player who isn't careful turns at least one NPC hostile per run; a careful player can avoid it entirely.
    [Theory]
    [InlineData(1UL)]
    [InlineData(4UL)]
    [InlineData(7UL)]
    public void Balance_CarelessPlayer_TurnsTheCafeHostileWithinAMinute(ulong seed)
    {
        var (world, events, _) = Run(RepoPaths.File("scripts", "chaotic.json"), seed);

        var firstHostile = events.OfType<DreamTurnedHostile>().FirstOrDefault();
        firstHostile.Should().NotBeNull();
        (firstHostile!.Tick * world.TickSeconds).Should().BeInRange(5, 60);
    }

    /// <summary>
    /// Even the careless player can always finish: hiding and calming work, the kitchen has two entrances and nobody can
    /// plug a doorway. A careless linear script may see an attempt fail (e.g. a hide refused while a hostile NPC watches),
    /// so timeouts are allowed here — finishing is what matters.
    /// </summary>
    [Theory]
    [InlineData(1UL)]
    [InlineData(4UL)]
    [InlineData(7UL)]
    public void ChaoticRun_HidesCalmsAndFinishes(ulong seed)
    {
        var (world, events, _) = Run(RepoPaths.File("scripts", "chaotic.json"), seed);

        world.State.Mission.Completed.Should().BeTrue("hiding and calming let even a careless player finish");
        events.OfType<DreamTurnedHostile>().Should().NotBeEmpty();
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(4UL)]
    [InlineData(7UL)]
    public void Balance_NormalHumanPlayer_TurnsAtLeastOneNpcHostile_AndStillFinishes(ulong seed)
    {
        var (world, _, _) = Run(RepoPaths.File("scripts", "human.json"), seed);

        world.State.Dream.HostileEpisodes.Should().BeGreaterThanOrEqualTo(1);
        world.State.Mission.Completed.Should().BeTrue();
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(4UL)]
    [InlineData(7UL)]
    public void Balance_CarefulPlayer_AvoidsHostilityEntirely(ulong seed)
    {
        var (world, _, runner) = Run(RepoPaths.File("scripts", "sneaky.json"), seed);

        runner.Timeouts.Should().Be(0, string.Join("\n", runner.Messages));
        world.State.Mission.Completed.Should().BeTrue();
        world.State.Dream.HostileEpisodes.Should().Be(0);
        world.State.Dream.Collapses.Should().Be(0);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(7UL)]
    public void Balance_SpottedButRecovering_FinishesWithoutCollapse(ulong seed)
    {
        var (world, _, runner) = Run(RepoPaths.File("godot", "Tests", "smoke_script.json"), seed);

        runner.Timeouts.Should().Be(0, string.Join("\n", runner.Messages));
        world.State.Mission.Completed.Should().BeTrue();
        world.State.Dream.HostileEpisodes.Should().BeLessThanOrEqualTo(2);
        world.State.Dream.Collapses.Should().Be(0);
    }
}
