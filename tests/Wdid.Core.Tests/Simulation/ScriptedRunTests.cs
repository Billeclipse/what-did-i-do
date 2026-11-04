using Wdid.Core.Events;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Simulation;

/// <summary>
/// Runs the repository's scripts headless, so the scenarios behind SimRunner and the Godot smoke test stay valid.
/// Every run fails on a required wait that timed out (<see cref="ScriptAssertions"/>).
/// </summary>
public sealed class ScriptedRunTests
{
    /// <summary>The seeds balance sweeps use (docs/progress.md).</summary>
    public static TheoryData<ulong> SweptSeeds => new() { 1UL, 2UL, 3UL, 4UL, 5UL, 7UL };

    public static (World World, List<IWorldEvent> Events, ScriptRunner Runner) Run(string path, ulong seed = 7)
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig, seed);
        var runner = new ScriptRunner(world, CommandScript.Load(path));
        while (!runner.Finished && !world.State.Mission.Completed) { runner.BeforeTick(); world.Tick(); }
        runner.ShouldHaveNoRequiredTimeouts();
        return (world, events, runner);
    }

    [Fact]
    public void SmokeScenario_HitsEveryBeat()
    {
        var (world, events, _) = Run(RepoPaths.File("godot", "Tests", "smoke_script.json"));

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
    [MemberData(nameof(SweptSeeds))]
    public void Balance_CarelessPlayer_TurnsTheCafeHostileWithinAMinute(ulong seed)
    {
        var (world, events, _) = Run(RepoPaths.File("scripts", "chaotic.json"), seed);

        var firstHostile = events.OfType<DreamTurnedHostile>().FirstOrDefault();
        firstHostile.Should().NotBeNull();
        (firstHostile!.Tick * world.TickSeconds).Should().BeInRange(5, 60);
    }

    /// <summary>
    /// The careless player's job: get caught and see the dream collapse, then — respawned at the checkpoint — still be
    /// able to finish (the kitchen has two entrances, nobody can plug a doorway). Hiding and calming have their own
    /// scenario (<c>fail-minigame.json</c>).
    /// </summary>
    [Theory]
    [MemberData(nameof(SweptSeeds))]
    public void ChaoticRun_GetsCaught_CollapsesAndStillFinishes(ulong seed)
    {
        var (world, events, _) = Run(RepoPaths.File("scripts", "chaotic.json"), seed);

        events.OfType<DreamTurnedHostile>().Should().NotBeEmpty();
        world.State.Dream.Collapses.Should().BeGreaterThanOrEqualTo(1, "a careless player who doesn't run away gets caught");
        world.State.Mission.Completed.Should().BeTrue("a collapse sends you back to the checkpoint, it never ends the run");
    }

    /// <summary>
    /// No death spiral: after one collapse (residual suspicion, kept wariness, step rewound) a player who then plays carefully
    /// still finishes and never collapses again.
    /// </summary>
    [Theory]
    [MemberData(nameof(SweptSeeds))]
    public void AfterOneCollapse_ACarefulPlayerStillFinishes_WithoutASecondCollapse(ulong seed)
    {
        var (world, _, _) = Run(RepoPaths.File("scripts", "caught-then-careful.json"), seed);

        world.State.Dream.Collapses.Should().Be(1);
        world.State.Dream.HostileEpisodes.Should().Be(1, "playing carefully after the collapse never turns anyone hostile again");
        world.State.Mission.Completed.Should().BeTrue();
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
        var (world, _, _) = Run(RepoPaths.File("scripts", "sneaky.json"), seed);

        world.State.Mission.Completed.Should().BeTrue();
        world.State.Dream.HostileEpisodes.Should().Be(0);
        world.State.Dream.Collapses.Should().Be(0);
    }

    [Theory]
    [InlineData(1UL)]
    [InlineData(7UL)]
    public void Balance_SpottedButRecovering_FinishesWithoutCollapse(ulong seed)
    {
        var (world, _, _) = Run(RepoPaths.File("godot", "Tests", "smoke_script.json"), seed);

        world.State.Mission.Completed.Should().BeTrue();
        world.State.Dream.HostileEpisodes.Should().BeLessThanOrEqualTo(2);
        world.State.Dream.Collapses.Should().Be(0);
    }
}
