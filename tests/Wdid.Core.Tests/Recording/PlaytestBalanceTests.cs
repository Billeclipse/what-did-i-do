using Wdid.Core.Config;
using Wdid.Core.Recording;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Recording;

/// <summary>
/// The four real runs of playtest 2 (<c>playtests/2026-11-14</c>) as balance tests: their inputs are replayed under
/// today's data minus the P1 pressure rules (a loose replay) and judged up to the tick where the run stops being what the player did — the same
/// numbers <c>SimRunner --replay-loose</c> prints. Scripts say what a designed player does; these say what real ones did.
/// </summary>
public sealed class PlaytestBalanceTests
{
    private const string Playtest = "2026-11-14";

    private sealed record Outcome(World World, LooseReplayStats Stats, ReplayDivergence Divergence);

    private static readonly GameConfig Today = TestWorlds.WithoutPressure(TestWorlds.DefaultConfig);

    private static Outcome Replay(string run)
    {
        var path = RepoPaths.File("playtests", Playtest, run + ".json");
        var recording = RunRecording.Load(path);
        var recordedData = RecordedData.Find(path, recording, Today);
        recordedData.Should().NotBeNull($"playtests/{Playtest}/{RecordedData.FolderName} must hold the data {recording.DataVersion} the run was recorded with");

        var world = ReplayRunner.CreateLooseWorld(Today, recording);
        var replay = new ReplayRunner(world, recording);
        var divergence = new ReplayDivergence(recordedData!, recording);
        var stats = new LooseReplayStats(world, divergence);
        while (!replay.Finished && !world.State.Mission.Completed)
        {
            replay.BeforeTick();
            world.Tick();
            divergence.AfterTick(world);
            stats.AfterTick();
        }

        return new Outcome(world, stats, divergence);
    }

    private static float HostileAt => Today.Balance.States.HostileEnter;

    [Fact]
    public void NormalPlay_TurnsTheDreamHostileAboutOnce()
    {
        // Recorded: 21 acts, 0 hostile, peak 0.45 — nobody felt watched. One blatant act in plain sight must now count.
        var run = Replay("normal");

        run.Stats.HostileUntilDivergence.Should().BeInRange(1, 2);
        run.Stats.CollapsesUntilDivergence.Should().Be(0, "normal play is chased, not caught");
        run.Stats.NpcsReaching(HostileAt).Should().BeGreaterThanOrEqualTo(1);
    }

    [Fact]
    public void RudePlay_TurnsSeveralNpcsHostile_AndCollapsesTheDream()
    {
        // Recorded: 164 acts, 4 hostile episodes and 3 collapses in 115 s — 2 and 1 of them before 76.8 s, where the loose
        // replay diverges (the alarm changes how the town moves). What must hold up to there: early, broad hostility and a collapse.
        var run = Replay("rude");

        run.Stats.HostileUntilDivergence.Should().BeGreaterThanOrEqualTo(2);
        run.Stats.NpcsReaching(HostileAt).Should().BeGreaterThanOrEqualTo(4, "a rude player has several Projections after them");
        run.Stats.CollapsesUntilDivergence.Should().BeGreaterThanOrEqualTo(1);
        run.Stats.FirstHostileSeconds.Should().BeLessThan(45);
    }

    [Fact]
    public void CarefulPlay_NeverTurnsAnyoneHostile()
    {
        // Recorded: 25 acts, 0 hostile. Careful must stay safe with room to spare, for the whole run.
        var run = Replay("careful");

        (run.Divergence.Reason ?? "").Should().Match(r => r == "" || r.StartsWith("mission step differs (catch_train vs leave_quietly)"),
            "nothing chases or blocks a careful player, so the inputs keep their meaning; since P2.1 the alley already counts as outside");
        run.World.State.Dream.HostileEpisodes.Should().Be(0);
        run.World.State.Dream.Collapses.Should().Be(0);
        run.Stats.PeakWholeRun.Values.Max().Should().BeLessThan(HostileAt - 0.15f, "a margin, not a near miss");
        run.World.State.Mission.Completed.Should().BeTrue();
    }

    /// <summary>Playtest 3's natural run finished layer 1 with 0 hostile by bending the cabinet open two tiles behind the chef.</summary>
    [Fact]
    public void NaturalPlayOfPlaytestThree_NoLongerPassesLayerOneUnharmed()
    {
        var recording = RunRecording.Load(RepoPaths.File("playtests", "2026-12-22", "natural.json"));
        var world = ReplayRunner.CreateLooseWorld(TestWorlds.DefaultConfig, recording);
        var replay = new ReplayRunner(world, recording);
        while (!replay.Finished && world.State.Dream.HostileEpisodes == 0) { replay.BeforeTick(); world.Tick(); }

        world.State.Dream.HostileEpisodes.Should().Be(1);
        world.State.Layer.Number.Should().Be(1);
        world.State.Mission.Completed.Should().BeFalse();
    }

    [Fact]
    public void PesteringOnePerson_StillTurnsThatPersonHostile()
    {
        // Recorded: 133 acts, 1 hostile (street_walker_1). Shock and alarm are about heavy acts; this path must not get lost.
        var run = Replay("one-person");

        run.Stats.HostileUntilDivergence.Should().BeGreaterThanOrEqualTo(1);
        run.Stats.PeakUntilDivergence["street_walker_1"].Should().BeGreaterThanOrEqualTo(HostileAt);
    }

    [Theory]
    [InlineData("normal")]
    [InlineData("rude")]
    [InlineData("one-person")]
    [InlineData("careful")]
    public void EveryRun_HasItsRecordedDataNextToIt(string run)
    {
        var path = RepoPaths.File("playtests", Playtest, run + ".json");
        var recording = RunRecording.Load(path);

        var snapshot = GameDataLoader.LoadFromDirectory(RepoPaths.File("playtests", Playtest, RecordedData.FolderName));

        snapshot.DataVersion.Should().Be(recording.DataVersion);
        snapshot.Balance.Suspicion.ShockSuspicion.Should().Be(0, "the runs were recorded before witness shock existed");
    }

    [Fact]
    public void RecordedData_IsTheBuiltInDataWhenItMatches_AndNothingWhenThereIsNoSnapshot()
    {
        var recording = RunRecording.Load(RepoPaths.File("playtests", Playtest, "careful.json"));
        var elsewhere = Path.Combine(Path.GetTempPath(), "wdid-no-snapshot-here", "careful.json");

        RecordedData.Find(elsewhere, recording with { DataVersion = Today.DataVersion }, Today).Should().BeSameAs(Today);
        RecordedData.Find(elsewhere, recording, Today).Should().BeNull("the built-in data has moved on and there is no data folder there");
    }
}
