using Wdid.Core.Config;
using Wdid.Core.Layers;
using Wdid.Core.Recording;
using Wdid.Core.Simulation;
using Wdid.Core.Summary;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Summary;

/// <summary>Milestone V1: the title a run earns, the next goal, and the player's records.</summary>
public sealed class RunWordsTests
{
    private static readonly GameConfig Config = TestWorlds.DefaultConfig;

    /// <summary>An ordinary run, with some numbers changed.</summary>
    private static Dictionary<string, double> Run(params (string Stat, double Value)[] changed)
    {
        var stats = RunStats.Names.ToDictionary(n => n, _ => 0.0);
        (stats["seconds"], stats["noticed"], stats["hostile"], stats["hides"]) = (400, 20, 1, 2);
        foreach (var (stat, value) in changed) stats[stat] = value;
        return stats;
    }

    [Fact]
    public void EveryTitle_CanBeEarned_AndAnOrdinaryRunGetsTheLast()
    {
        string Title(params (string, double)[] changed) => RunWords.TitleFor(Config, Run(changed))!.Id;

        Title().Should().Be("sleepwalker");
        var earned = new[]
        {
            Title(("noticed", 0)), Title(("thrownOut", 1)), Title(("hostile", 6)), Title(("changes", 8)), Title(("seconds", 200)),
            Title(("served", 4)), Title(("hides", 9)), Title(("hostile", 0)), Title(),
        };
        earned.Should().Equal(Config.Titles!.Titles.Select(t => t.Id));
        Title(("noticed", 0), ("hostile", 0), ("seconds", 200)).Should().Be("ghost", "the rarest comes first");
    }

    [Fact]
    public void Playtest5_IsTheEmployeeOfTheNight()
    {
        var path = RepoPaths.File("playtests", "2026-12-22c", "run-2026-12-22_02-53-15.json");
        var recording = RunRecording.Load(path);
        var world = ReplayRunner.CreateWorld(RecordedData.Find(path, recording, Config)!, recording);
        var replay = new ReplayRunner(world, recording);
        while (!replay.Finished) { replay.BeforeTick(); world.Tick(); }

        var stats = RunStats.Of(LayerReport.Stays(world), world.State.Log);

        stats["seconds"].Should().BeApproximately(342, 0.5);
        stats["hostile"].Should().Be(3);
        stats["collapses"].Should().Be(1);
        stats["served"].Should().Be(4);
        RunWords.TitleFor(Config, stats)!.Id.Should().Be("employee");
    }

    [Fact]
    public void TheNextGoal_IsTheNextMilderVerdict_ThenABetterTime()
    {
        RunWords.NextGoal(Config, new BestResult(342, "disturbing")).Should().Contain("wary");
        RunWords.NextGoal(Config, new BestResult(342, "wary")).Should().Contain("curious");
        RunWords.NextGoal(Config, new BestResult(342, "curious")).Should().Be("The dream has never barely noticed you.");
        RunWords.NextGoal(Config, new BestResult(341.9, "unnoticed")).Should().Contain("5:42");
        RunWords.NextGoal(Config, null).Should().BeNull();
        RunWords.NextGoal(Config with { Titles = null }, new BestResult(1, "wary")).Should().BeNull();
    }

    [Fact]
    public void Records_KeepTheBestTimeAndTheBestVerdict_EachOnItsOwn()
    {
        var (first, isNew) = DreamRecords.Empty.WithLayer(Config.Verdicts, 2, 120, "wary");
        isNew.Should().Be(new NewBest(false, false, First: true), "a first result beats nothing");

        var (second, slowerButCalmer) = first.WithLayer(Config.Verdicts, 2, 150, "unnoticed");
        slowerButCalmer.Should().Be(new NewBest(false, true));
        second.Layers[2].Should().Be(new BestResult(120, "unnoticed"));

        second.WithLayer(Config.Verdicts, 2, 120, "unnoticed").New.Any.Should().BeFalse("the same again is no new best");
        second.WithOverall(Config.Verdicts, 342, "wary").Records.Overall.Should().Be(new BestResult(342, "wary"));
        second.WithLayer(Config.Verdicts, 2, 119, null).Records.Layers[2].Should().Be(new BestResult(119, "unnoticed"));
        first.WithLayer(Config.Verdicts, 2, 500, "wary").Records.Layers[2].Seconds.Should().Be(120);
    }

    [Fact]
    public void Records_SurviveSaving()
    {
        var records = DreamRecords.Empty.WithLayer(Config.Verdicts, 1, 89.25, "wary").Records.WithOverall(Config.Verdicts, 342, "wary").Records;

        var read = DreamRecords.Parse(records.ToJson(), out var intact);

        intact.Should().BeTrue();
        read.Should().BeEquivalentTo(records);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("{ \"overall\": ")]
    [InlineData("\0\0\0\0")]
    [InlineData("{ \"overall\": 5 }")]
    [InlineData("{ \"layers\": { \"one\": { \"seconds\": 5 } } }")]
    [InlineData("{ \"layers\": { \"1\": null, \"-3\": { \"seconds\": 5 } } }")]
    [InlineData("{ \"overall\": { \"seconds\": \"NaN\", \"verdict\": \"wary\" }, \"layers\": null }")]
    [InlineData("{ \"overall\": { \"seconds\": 1e999 } }")]
    [InlineData("{ \"overall\": { \"seconds\": -1 } }")]
    public void ABrokenFile_IsJustNoRecords(string? text)
    {
        var read = DreamRecords.Parse(text, out var intact);

        intact.Should().BeFalse();
        read.Should().BeEquivalentTo(DreamRecords.Empty);
        read.WithOverall(Config.Verdicts, 1, "wary").New.First.Should().BeTrue();
    }

    [Fact]
    public void AnUnknownVerdict_IsReplacedByAnyRealOne()
    {
        var read = DreamRecords.Parse("{ \"overall\": { \"seconds\": 100, \"verdict\": \"from_another_version\" } }", out _);

        RunWords.NextGoal(Config, read.Overall).Should().BeNull();
        read.WithOverall(Config.Verdicts, 200, "disturbing").Records.Overall.Should().Be(new BestResult(100, "disturbing"));
    }

    [Fact]
    public void TitleData_IsChecked_ButNotPartOfTheDataVersion()
    {
        var t = Config.Titles!;
        IReadOnlyList<string> Errors(TitlesConfig titles) => ConfigValidator.Validate(Config with { Titles = titles });
        Errors(t).Should().BeEmpty();
        Errors(t with { Titles = t.Titles.SkipLast(1).ToList() }).Should().Contain(e => e.Contains("last title"));
        Errors(t with { Titles = t.Titles.Prepend(t.Titles[0] with { Id = "x", When = new[] { new TitleConditionConfig { Stat = "luck", Min = 1 } } }).ToList() }).Should().Contain(e => e.Contains("unknown stat 'luck'"));
        Errors(t with { Titles = t.Titles.Prepend(t.Titles[0]).ToList() }).Should().Contain(e => e.Contains("used twice"));
        Errors(t with { Goals = new Dictionary<string, string>() }).Should().Contain(e => e.Contains("no goal 'unnoticed'"));

        ConfigValidator.Validate(Config with { Mission = Config.Mission with { Train = Config.Mission.Train! with { Zone = "airport" } } }).Should().Contain(e => e.Contains("unknown zone 'airport'"));
        ConfigValidator.Validate(Config with { Mission = Config.Mission with { Train = Config.Mission.Train! with { ArriveSeconds = 500 } } }).Should().Contain(e => e.Contains("stay away longer"));
    }
}
