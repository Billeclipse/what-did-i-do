using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.Summary;
using Wdid.Core.Tests.Support;
using Wdid.Judgment;

namespace Wdid.Core.Tests.Summary;

public sealed class LevelSummaryTests
{
    private static World RunScript(string name, ulong seed = 7)
    {
        var world = World.CreateNew(TestWorlds.DefaultConfig, seed);
        var runner = new ScriptRunner(world, CommandScript.Load(RepoPaths.File("scripts", name)));
        while (!runner.Finished && !world.State.Mission.Completed) { runner.BeforeTick(); world.Tick(); }
        runner.ShouldHaveNoRequiredTimeouts();
        return world;
    }

    [Fact]
    public void ChaoticRun_SummaryMatchesTheWorldCounters()
    {
        var world = RunScript("chaotic.json");

        var summary = LevelSummaryBuilder.Build(world.Config, world.State.Log, world.State.Tick);

        summary.Anomalies.Should().BeGreaterThan(5);
        summary.NoticedAnomalies.Should().BeGreaterThan(0).And.BeLessThanOrEqualTo(summary.Anomalies);
        summary.Strangest.Should().NotBeNull();
        summary.Strangest!.Reason.Should().NotBeEmpty();
        summary.TopAnomalies.Should().HaveCountLessThanOrEqualTo(3).And.OnlyHaveUniqueItems(a => a.Reason);
        summary.HostileEpisodes.Should().Be(world.State.Dream.HostileEpisodes);
        summary.DreamCollapses.Should().Be(world.State.Dream.Collapses);
        summary.MiniGamesWon.Should().Be(world.State.MiniGames.Won);
        summary.MiniGamesFailed.Should().Be(world.State.MiniGames.Failed);
        summary.SecondsHidden.Should().BeApproximately(world.State.Player.HiddenSeconds, 0.11);
        summary.AnomaliesByNorm.Values.Sum().Should().Be(summary.Anomalies);
        summary.Replay.HasFindings.Should().BeTrue("re-judging the log finds the same kind of strangeness");
    }

    [Fact]
    public void Strangest_PrefersNoticedAnomalies()
    {
        var log = new ActionLog();
        log.Append(ActionRecord.Create(1, ActorIds.World, ActionTypes.Anomaly, tags: new[] { "bend" },
            properties: new Dictionary<string, string> { ["anomalyId"] = "1", ["score"] = "1", ["reason"] = "unseen bend" }));
        log.Append(ActionRecord.Create(2, ActorIds.World, ActionTypes.Anomaly, tags: new[] { "pace" },
            properties: new Dictionary<string, string> { ["anomalyId"] = "2", ["score"] = "0.5", ["reason"] = "seen run" }));
        log.Append(ActionRecord.Create(2, "npc", ActionTypes.AnomalyNoticed, properties: new Dictionary<string, string> { ["anomalyId"] = "2" }));

        var summary = LevelSummaryBuilder.Build(TestWorlds.DefaultConfig, log, 10);

        summary.Strangest!.Reason.Should().Be("seen run");
        summary.Anomalies.Should().Be(2);
        summary.NoticedAnomalies.Should().Be(1);
    }

    [Fact]
    public void EmptyLog_GivesAnEmptySummary()
    {
        var summary = LevelSummaryBuilder.Build(TestWorlds.DefaultConfig, new ActionLog(), 100);

        summary.Anomalies.Should().Be(0);
        summary.Strangest.Should().BeNull();
        summary.SecondsHidden.Should().Be(0);
        summary.MissionSeconds.Should().BeApproximately(5, 1e-6);
    }
}
