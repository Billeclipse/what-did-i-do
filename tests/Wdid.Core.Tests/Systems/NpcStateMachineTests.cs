using Wdid.Core.Config;
using Wdid.Core.State;
using Wdid.Core.Systems;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

public sealed class NpcStateMachineTests
{
    private static readonly NpcStateConfig Cfg = TestWorlds.DefaultConfig.Balance.States;
    private static NpcMood Next(NpcMood m, float s, bool sees = true, float unseen = 0, float inState = 10) =>
        NpcStateMachine.Next(m, s, inState, sees, unseen, Cfg);

    [Fact]
    public void RisingSuspicion_PassesThroughStatesInOrder()
    {
        var mood = NpcMood.Friendly;
        var visited = new List<NpcMood> { mood };
        for (var i = 0; i < 10; i++)
        {
            var next = Next(mood, 1.0f);
            if (next != mood) visited.Add(next);
            mood = next;
        }

        visited.Should().Equal(NpcMood.Friendly, NpcMood.Uneasy, NpcMood.Suspicious, NpcMood.Hostile);
    }

    [Fact]
    public void Thresholds_ComeFromConfig()
    {
        Next(NpcMood.Friendly, Cfg.UneasyEnter - 0.001f).Should().Be(NpcMood.Friendly);
        Next(NpcMood.Friendly, Cfg.UneasyEnter).Should().Be(NpcMood.Uneasy);
        Next(NpcMood.Uneasy, Cfg.SuspiciousEnter).Should().Be(NpcMood.Suspicious);
        Next(NpcMood.Suspicious, Cfg.HostileEnter).Should().Be(NpcMood.Hostile);
    }

    [Theory]
    [InlineData(NpcMood.Uneasy)]
    [InlineData(NpcMood.Suspicious)]
    public void Hysteresis_ValuesBetweenExitAndEnter_KeepTheState(NpcMood mood)
    {
        var (exit, enter) = mood == NpcMood.Uneasy ? (Cfg.UneasyExit, Cfg.SuspiciousEnter) : (Cfg.SuspiciousExit, Cfg.HostileEnter);

        foreach (var s in new[] { exit, (exit + enter) / 2, enter - 0.001f })
            Next(mood, s).Should().Be(mood, $"suspicion {s} lies inside the hysteresis band");
    }

    [Fact]
    public void SuspicionWobblingAroundAThreshold_DoesNotFlicker()
    {
        var mood = NpcMood.Friendly;
        var changes = 0;
        for (var i = 0; i < 200; i++)
        {
            var s = Cfg.UneasyEnter + (i % 2 == 0 ? 0.01f : -0.01f);
            var next = Next(mood, s);
            if (next != mood) changes++;
            mood = next;
        }

        changes.Should().Be(1, "it becomes Uneasy once and stays (exit threshold is lower)");
        mood.Should().Be(NpcMood.Uneasy);
    }

    [Fact]
    public void MinimumTimeInState_IsRespected()
    {
        NpcStateMachine.Next(NpcMood.Friendly, 1f, Cfg.MinStateSeconds - 0.01f, true, 0, Cfg).Should().Be(NpcMood.Friendly);
        NpcStateMachine.Next(NpcMood.Friendly, 1f, Cfg.MinStateSeconds, true, 0, Cfg).Should().Be(NpcMood.Uneasy);
    }

    [Fact]
    public void Hostile_LosingSight_GoesSearching_ThenCalming_ThenFriendly()
    {
        Next(NpcMood.Hostile, 0.9f, sees: false, unseen: Cfg.LoseSightSeconds - 0.01f).Should().Be(NpcMood.Hostile);
        Next(NpcMood.Hostile, 0.9f, sees: false, unseen: Cfg.LoseSightSeconds).Should().Be(NpcMood.Searching);
        Next(NpcMood.Searching, 0.9f, sees: true).Should().Be(NpcMood.Hostile, "spotting the player again re-engages");
        Next(NpcMood.Searching, 0.9f, sees: false).Should().Be(NpcMood.Searching);
        Next(NpcMood.Searching, Cfg.SearchingExit - 0.01f, sees: false).Should().Be(NpcMood.Calming);
        Next(NpcMood.Calming, Cfg.FriendlyBelow).Should().Be(NpcMood.Calming);
        Next(NpcMood.Calming, Cfg.FriendlyBelow - 0.01f).Should().Be(NpcMood.Friendly);
        Next(NpcMood.Calming, Cfg.UneasyEnter).Should().Be(NpcMood.Uneasy);
    }

    [Fact]
    public void ConfigThresholds_AreOrderedForHysteresis()
    {
        Cfg.UneasyExit.Should().BeLessThan(Cfg.UneasyEnter);
        Cfg.SuspiciousExit.Should().BeLessThan(Cfg.SuspiciousEnter);
        Cfg.FriendlyBelow.Should().BeLessThan(Cfg.UneasyExit);
        Cfg.SuspiciousEnter.Should().BeLessThan(Cfg.HostileEnter);
    }
}
