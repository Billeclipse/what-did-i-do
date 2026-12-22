using Wdid.Core.Config;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Config;

public sealed class GameDataLoaderTests
{
    [Fact]
    public void DefaultData_LoadsAndValidates()
    {
        var config = GameDataLoader.LoadDefault();

        config.Level.Npcs.Should().HaveCountGreaterThanOrEqualTo(15).And.HaveCountLessThanOrEqualTo(25);
        config.Level.HidingSpots.Should().HaveCountGreaterThanOrEqualTo(5);
        config.Mission.Steps.Select(s => s.Id).Should().Equal("order_coffee", "find_briefcase", "leave_quietly", "catch_train", "hand_over");
        config.Norms.Norms.Select(n => n.Id).Should().Contain(new[] { "pace", "private", "theft", "conformity", "bend", "linger" }, "the six starter norms").And.Contain("discretion");
        ConfigValidator.Validate(config).Should().BeEmpty();
    }

    [Fact]
    public void DataFolderCopiedToOutput_MatchesEmbedded()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Data");

        var fromDisk = GameDataLoader.LoadFromDirectory(folder);

        fromDisk.Level.Rows.Should().Equal(GameDataLoader.LoadDefault().Level.Rows);
    }

    [Fact]
    public void Validator_ReportsRaggedRowsAndUnknownCharacters()
    {
        var good = TestWorlds.Custom(new[] { "#####", "#...#", "#####" }, 1, 1);
        var bad = good with { Level = good.Level with { Rows = new[] { "#####", "#..?#", "####" } } };

        var errors = ConfigValidator.Validate(bad);

        errors.Should().Contain(e => e.Contains("row 2 has length 4")).And.Contain(e => e.Contains("unknown character '?'"));
    }

    [Fact]
    public void Validator_ReportsNpcRoutedIntoWall()
    {
        var good = TestWorlds.Custom(new[] { "#####", "#...#", "#####" }, 1, 1);
        var bad = good with { Level = good.Level with { Npcs = new[] { TestWorlds.Npc("n", 1, 1, extraStops: (0, 0)) } } };

        ConfigValidator.Validate(bad).Should().Contain(e => e.Contains("routine tile (0,0) is not walkable"));
    }

    [Fact]
    public void Parse_ReportsSourceNameOnBadJson()
    {
        var act = () => GameDataLoader.Parse<BalanceConfig>("{ \"simulation\": 3 }", "balance.json");

        act.Should().Throw<InvalidDataException>().WithMessage("balance.json*");
    }
}
