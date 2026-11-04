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

    [Fact]
    public void SneakyScript_FinishesTheMission()
    {
        var (world, _, runner) = Run(RepoPaths.File("scripts", "sneaky.json"));

        runner.Timeouts.Should().Be(0, string.Join("\n", runner.Messages));
        world.State.Mission.Completed.Should().BeTrue();
    }
}
