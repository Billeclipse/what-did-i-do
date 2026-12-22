using Wdid.Core.Config;
using Wdid.Core.MiniGames;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.MiniGames;

public sealed class MiniGameTests
{
    private static readonly MiniGamesConfig Cfg = TestWorlds.DefaultConfig.Balance.MiniGames;
    private const float Dt = 0.05f;

    public static IEnumerable<object[]> AllGames() => MiniGameRegistry.CreateDefault(Cfg).Ids.Select(id => new object[] { id });

    private static IMiniGame Create(string id, int seed = 11)
    {
        var game = MiniGameRegistry.CreateDefault(Cfg).Create(id);
        game.Start(seed);
        return game;
    }

    /// <summary>Plays with the auto-player; returns the number of ticks it took.</summary>
    public static int PlayToEnd(IMiniGame game, bool win, int maxTicks = 2000)
    {
        for (var t = 0; t < maxTicks; t++)
        {
            if (game.Status != MiniGameStatus.Running) return t;
            var input = game.SuggestInput(win);
            if (input is not null) game.Apply(input);
            if (game.Status == MiniGameStatus.Running) game.Tick(Dt);
        }

        return maxTicks;
    }

    [Theory]
    [MemberData(nameof(AllGames))]
    public void CorrectInput_Wins(string id)
    {
        var game = Create(id);
        PlayToEnd(game, win: true);
        game.Status.Should().Be(MiniGameStatus.Succeeded);
    }

    [Theory]
    [MemberData(nameof(AllGames))]
    public void WrongInput_Loses(string id)
    {
        var game = Create(id);
        PlayToEnd(game, win: false);
        game.Status.Should().Be(MiniGameStatus.Failed);
    }

    [Theory]
    [MemberData(nameof(AllGames))]
    public void NoInput_EventuallyLosesOnTime(string id)
    {
        var game = Create(id);
        for (var t = 0; t < 2000 && game.Status == MiniGameStatus.Running; t++) game.Tick(Dt);
        game.Status.Should().Be(MiniGameStatus.Failed);
    }

    [Theory]
    [MemberData(nameof(AllGames))]
    public void SaveAndLoad_MidGame_ContinuesIdentically(string id)
    {
        var a = Create(id, seed: 5);
        for (var t = 0; t < 30; t++) { var i = a.SuggestInput(true); if (i is not null) a.Apply(i); a.Tick(Dt); }
        var b = MiniGameRegistry.CreateDefault(Cfg).Create(id);
        b.LoadState(a.SaveState());

        PlayToEnd(a, true).Should().Be(PlayToEnd(b, true));
        b.SaveState().Should().Be(a.SaveState());
    }

    [Theory]
    [MemberData(nameof(AllGames))]
    public void SameSeed_SameGame(string id) => Create(id, 99).SaveState().Should().Be(Create(id, 99).SaveState());

    [Fact]
    public void Breathe_HoldingTooLong_IsAMistake()
    {
        var game = (BreatheGame)Create(BreatheGame.GameId);
        game.Apply(MiniGameInput.Press);
        for (var t = 0; t < 60; t++) game.Tick(Dt);

        game.Mistakes.Should().Be(1);
        game.Holding.Should().BeFalse();
        game.GoodBreaths.Should().Be(0);
    }

    [Fact]
    public void Totem_IgnoresInputWhileShowing_AndOneWrongSymbolLoses()
    {
        var game = (TotemGame)Create(TotemGame.GameId);
        game.Sequence.Count.Should().BeInRange(Cfg.Totem.MinLength, Cfg.Totem.MaxLength);
        game.Apply(MiniGameInput.Choose((game.Sequence[0] + 1) % Cfg.Totem.SymbolCount));
        game.Status.Should().Be(MiniGameStatus.Running, "input during the show phase is ignored");

        while (game.Showing) game.Tick(Dt);
        game.Apply(MiniGameInput.Choose(game.Sequence[0]));
        game.Entered.Should().Be(1);
        game.Apply(MiniGameInput.Choose((game.Sequence[1] + 1) % Cfg.Totem.SymbolCount));
        game.Status.Should().Be(MiniGameStatus.Failed);
    }

    [Fact]
    public void Kick_MissResetsTheStreak_HitsShrinkTheZone()
    {
        var game = (KickGame)Create(KickGame.GameId);
        var startWidth = game.ZoneWidth;
        while (game.SuggestInput(true) is null) game.Tick(Dt);
        game.Apply(MiniGameInput.Press);
        game.Streak.Should().Be(1);
        game.ZoneWidth.Should().BeLessThan(startWidth);

        while (game.SuggestInput(false) is null) game.Tick(Dt);
        game.Apply(MiniGameInput.Press);
        game.Streak.Should().Be(0);
        game.Misses.Should().Be(1);
        game.Status.Should().Be(MiniGameStatus.Running);
    }

    [Fact]
    public void Registry_RejectsDuplicates_AndUnknownIds()
    {
        var registry = MiniGameRegistry.CreateDefault(Cfg);

        registry.Invoking(r => r.Register(BreatheGame.GameId, () => new BreatheGame(Cfg.Breathe))).Should().Throw<ArgumentException>();
        registry.Invoking(r => r.Create("chess")).Should().Throw<KeyNotFoundException>();
        registry.Ids.Should().Equal("breathe", "totem", "kick");
    }

    [Fact]
    public void Registry_AcceptsNewGamesWithoutOtherChanges()
    {
        var registry = MiniGameRegistry.CreateDefault(Cfg);
        registry.Register("breathe_again", () => new BreatheGame(Cfg.Breathe));

        registry.Create("breathe_again").Should().BeOfType<BreatheGame>();
    }
}
