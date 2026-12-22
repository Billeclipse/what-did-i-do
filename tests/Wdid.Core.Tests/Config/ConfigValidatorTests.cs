using Wdid.Core.Config;
using Wdid.Core.Missions;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Config;

public sealed class ConfigValidatorTests
{
    private static readonly GameConfig Good = TestWorlds.DefaultConfig;

    private static GameConfig WithStep(int index, Func<MissionStepConfig, MissionStepConfig> change)
    {
        var steps = Good.Mission.Steps.ToList();
        steps[index] = change(steps[index]);
        return Good with { Mission = Good.Mission with { Steps = steps } };
    }

    private static GameConfig WithObjective(int index, Func<ObjectiveConfig, ObjectiveConfig> change) =>
        WithStep(index, s => s with { Objective = change(s.Objective) });

    private static IReadOnlyList<string> Errors(GameConfig config) => ConfigValidator.Validate(config);

    [Fact]
    public void DefaultData_IsValid() => Errors(Good).Should().BeEmpty();

    [Theory]
    [InlineData(0, "item")]    // hold_item
    [InlineData(1, "item")]    // hold_item
    [InlineData(3, "zone")]    // catch_train
    [InlineData(4, "item")]    // give_item
    public void MissingRequiredObjectiveFields_AreReported(int step, string field)
    {
        var config = WithObjective(step, o => o with { Target = field == "target" ? null : o.Target, Item = field == "item" ? null : o.Item,
            Zone = field == "zone" ? null : o.Zone });

        Errors(config).Should().Contain(e => e.Contains($"needs objective.{field}"));
    }

    [Fact]
    public void ReachZone_NeedsOneZone_OrZonesToBeOutsideOf()
    {
        Errors(WithObjective(2, o => o with { Outside = Array.Empty<string>() })).Should().Contain(e => e.Contains("needs objective.zone"));
        Errors(WithObjective(2, o => o with { Zone = "street" })).Should().Contain(e => e.Contains("both objective.zone and objective.outside"));
        Errors(WithObjective(2, o => o with { Outside = new[] { "attic" } })).Should().Contain(e => e.Contains("unknown zone 'attic'"));
    }

    [Fact]
    public void CatchTrain_NeedsPositiveTimings()
    {
        var config = WithObjective(3, o => o with { TrainWaitSeconds = 0, NextTrainSeconds = -1 });

        Errors(config).Should().Contain(e => e.Contains("trainWaitSeconds")).And.Contain(e => e.Contains("nextTrainSeconds"));
    }

    [Fact]
    public void UnknownItems_AreReported_ButItemsHandedOutByPropsAreKnown()
    {
        Errors(WithObjective(1, o => o with { Item = "golden_goose" })).Should().Contain(e => e.Contains("unknown item 'golden_goose'"));
        Errors(WithObjective(1, o => o with { Item = "coffee" })).Should().NotContain(e => e.Contains("item"), "the counter hands out coffee");
    }

    [Fact]
    public void GiveItem_TargetMustBeAContact()
    {
        Errors(WithObjective(4, o => o with { Target = "barista" })).Should().Contain(e => e.Contains("not a contact"));
        Errors(WithObjective(4, o => o with { Target = "nobody" })).Should().Contain(e => e.Contains("unknown NPC 'nobody'"));
    }

    [Fact]
    public void Interact_TargetMustExistAndBeInteractable()
    {
        Errors(WithObjective(0, o => o with { Type = "interact", Target = "lamp_west" })).Should().Contain(e => e.Contains("has no interaction"));
        Errors(WithObjective(0, o => o with { Type = "interact", Target = "ghost" })).Should().Contain(e => e.Contains("unknown 'ghost'"));
    }

    [Fact]
    public void UnknownObjectiveType_IsReported()
    {
        Errors(WithObjective(0, o => o with { Type = "dance" })).Should().Contain(e => e.Contains("unknown objective type 'dance'"));
    }

    [Fact]
    public void Checkpoints_MustBeWalkable_Reachable_AndNotRestricted()
    {
        Errors(WithStep(0, s => s with { CheckpointX = 0, CheckpointY = 0 })).Should().Contain(e => e.Contains("not walkable"));
        Errors(WithStep(0, s => s with { CheckpointX = 16, CheckpointY = 3 })).Should().Contain(e => e.Contains("restricted zone"));
    }

    [Fact]
    public void Checkpoint_CloserToTheGoalThanWhereTheStepStarts_IsReported()
    {
        // The old leave_quietly checkpoint: beside the café's front door, 4 tiles from the street it then led to — a careful
        // player starts at the cabinet, 14 tiles away, so a collapse would have carried the player most of the way out.
        Errors(WithStep(2, s => s with { CheckpointX = 6, CheckpointY = 12, Objective = new ObjectiveConfig { Type = "reach_zone", Zone = "street", Item = "briefcase" } }))
            .Should().ContainSingle(e => e.Contains("leave_quietly") && e.Contains("carry the player forward"));
    }

    [Theory]
    [InlineData(-0.1f)]
    [InlineData(0.75f)] // = states.hostileEnter
    public void CollapseResidualSuspicion_MustStayBelowHostile(float residual)
    {
        var config = Good with { Balance = Good.Balance with { Tension = Good.Balance.Tension with { CollapseResidualSuspicion = residual } } };

        Errors(config).Should().Contain(e => e.Contains("collapseResidualSuspicion"));
    }

    private static GameConfig WithSuspicion(Func<SuspicionConfig, SuspicionConfig> change) =>
        Good with { Balance = Good.Balance with { Suspicion = change(Good.Balance.Suspicion) } };

    [Fact]
    public void WitnessShock_NeedsItsThresholds_AndTheAlarmNeedsTheShock()
    {
        Errors(WithSuspicion(s => s with { ShockSuspicion = 1.2f })).Should().Contain(e => e.Contains("shockSuspicion"));
        Errors(WithSuspicion(s => s with { ShockMinWeight = 0 })).Should().Contain(e => e.Contains("shockMinWeight"), "every glimpsed act would shock");
        Errors(WithSuspicion(s => s with { ShockMinStrength = 0 })).Should().Contain(e => e.Contains("shockMinStrength"));
        Errors(WithSuspicion(s => s with { AlertShare = 1.5f })).Should().Contain(e => e.Contains("alertShare"));
        Errors(WithSuspicion(s => s with { AlertRadius = -1 })).Should().Contain(e => e.Contains("alertRadius"));
        Errors(WithSuspicion(s => s with { ShockSuspicion = 0 })).Should().Contain(e => e.Contains("alertRadius needs shockSuspicion"));
    }

    [Fact]
    public void WitnessShockAndAlarm_MayBeSwitchedOffTogether()
    {
        // Data from before the mechanic (playtest snapshots) has none of the keys: all 0 must be valid.
        Errors(WithSuspicion(s => s with { ShockSuspicion = 0, ShockMinWeight = 0, ShockMinStrength = 0, AlertRadius = 0, AlertShare = 0 }))
            .Should().BeEmpty();
    }

    [Fact]
    public void DuplicateStepIds_AreReported()
    {
        Errors(WithStep(1, s => s with { Id = "order_coffee" })).Should().Contain(e => e.Contains("duplicate step id 'order_coffee'"));
    }

    [Fact]
    public void NormWeightKeys_MustBeRealNorms()
    {
        Errors(WithStep(0, s => s with { NormWeights = new Dictionary<string, double> { ["pase"] = 1 } }))
            .Should().Contain(e => e.Contains("unknown norm 'pase'"));
        var zones = Good.Level.Zones.Select(z => z.Id == "park" ? z with { NormWeights = new Dictionary<string, double> { ["joy"] = 2 } } : z).ToList();
        Errors(Good with { Level = Good.Level with { Zones = zones } }).Should().Contain(e => e.Contains("zone 'park' weights unknown norm 'joy'"));
    }

    [Fact]
    public void Thresholds_MustBeOrderedWithHysteresis()
    {
        var states = Good.Balance.States;
        GameConfig With(NpcStateConfig s) => Good with { Balance = Good.Balance with { States = s } };

        Errors(With(states with { UneasyExit = states.UneasyEnter + 0.01f })).Should().Contain(e => e.Contains("uneasyExit"));
        Errors(With(states with { SuspiciousExit = states.SuspiciousEnter })).Should().Contain(e => e.Contains("suspiciousExit"));
        Errors(With(states with { HostileEnter = states.SuspiciousEnter - 0.01f })).Should().Contain(e => e.Contains("hostileEnter"));
        Errors(With(states with { SearchingExit = states.HostileEnter + 0.1f })).Should().Contain(e => e.Contains("searchingExit"));
    }

    [Fact]
    public void UnreachableHidingSpotsItemsAndTargets_AreReported()
    {
        var walledIn = new[] { "#########", "#...#...#", "#...#...#", "#########" };
        var level = TestWorlds.Custom(walledIn, 1, 1).Level with
        {
            HidingSpots = new[] { new HidingSpotConfig { Id = "far_bush", Kind = "bush", X = 6, Y = 1, HideAnomaly = 0 } },
            Items = new[] { new ItemConfig { Id = "far_gem", Name = "gem", X = 6, Y = 2, TheftScore = 0 } },
        };
        var mission = TestWorlds.SingleStepMission(1, 1) with
        {
            Steps = new[]
            {
                new MissionStepConfig
                {
                    Id = "s", Text = "s", CheckpointX = 1, CheckpointY = 1,
                    Objective = new ObjectiveConfig { Type = HoldItemObjective.TypeId, Item = "far_gem" },
                },
            },
        };

        var errors = ConfigValidator.Validate(Good with { Level = level, Mission = mission });

        errors.Should().Contain(e => e.Contains("hiding spot 'far_bush' cannot be reached"))
            .And.Contain(e => e.Contains("item 'far_gem' cannot be reached"));
    }

    [Fact]
    public void UnknownJsonKeys_AreRejected()
    {
        var json = GameDataLoader.ReadEmbedded(GameDataLoader.BalanceFile).Replace("\"hiding\": {", "\"hidding\": { \"x\": 1 }, \"hiding\": {");

        var act = () => GameDataLoader.Parse<BalanceConfig>(json, "balance.json");

        act.Should().Throw<InvalidDataException>().WithMessage("*hidding*");
    }
}
