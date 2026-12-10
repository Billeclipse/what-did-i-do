using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Judging;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;
using Wdid.Judgment;

namespace Wdid.Core.Tests.Roles;

/// <summary>
/// The default roles change what is strange only in their home zones, only for the acts they list, and the judgement
/// replayed from the log is the one made live (the worn role is stored on every record).
/// </summary>
public sealed class RoleNormTests
{
    private static readonly GameConfig Config = TestWorlds.DefaultConfig;
    private static Judge<DreamContext> Judge => DreamJudge.Create(Config.Norms);
    private static RoleConfig Role(string id) => Config.Roles!.Roles.Single(r => r.Id == id);

    private static ActionRecord Act(string type, string zone, string step, string? role, string[]? tags = null,
        Dictionary<string, string>? props = null)
    {
        var properties = new Dictionary<string, string>(props ?? new Dictionary<string, string>()) { ["step"] = step };
        if (role is not null) properties["role"] = role;
        return ActionRecord.Create(10, ActorIds.Player, type, zone, tags: tags, properties: properties);
    }

    private static double Score(ActionRecord record)
    {
        var context = DreamJudge.ContextFor(record, Config, Config.Mission.Steps[0], x => x);
        return Judge.Evaluate(record, new ActionLog(), context).Total;
    }

    private static string[] KitchenTags => Config.Level.Zones.Single(z => z.Id == "kitchen").Tags.ToArray();

    [Fact]
    public void DefaultData_HasTheWaiterAndTheConductor()
    {
        Config.Roles.Should().NotBeNull();
        Config.Roles!.Roles.Select(r => r.Id).Should().Equal("waiter", "conductor");
        Role("waiter").UniformSpots.Should().Equal("restroom");
        Role("conductor").UniformSpots.Should().Equal("phone_booth");
    }

    [Theory]
    [InlineData(ActionTypes.EnterZone)]
    [InlineData(ActionTypes.InZone)]
    public void AWaiterInTheKitchen_IsNormal_ButNotForSomeoneInTheirOwnClothes(string type)
    {
        Score(Act(type, "kitchen", "find_briefcase", "waiter", KitchenTags)).Should().Be(0);
        Score(Act(type, "kitchen", "find_briefcase", null, KitchenTags)).Should().BeGreaterThan(0);
    }

    [Fact]
    public void AWaiterStillMayNotOpenTheCabinet_PickPockets_OrRun()
    {
        Score(Act(ActionTypes.Unlock, "kitchen", "find_briefcase", "waiter", KitchenTags)).Should().BeGreaterThan(0);
        Score(Act(ActionTypes.TakeItem, "cafe", "order_coffee", "waiter", new[] { WellKnownTags.Pickpocket },
            new() { ["theftScore"] = "0.9" })).Should().BeGreaterThan(0);
        Score(Act(ActionTypes.Run, "cafe", "order_coffee", "waiter")).Should().Be(Score(Act(ActionTypes.Run, "cafe", "order_coffee", null)));
    }

    [Fact]
    public void AWaiterMayCarryThingsInTheCafe_ButTakingTheBriefcaseInTheKitchenIsStillTheft()
    {
        var cake = new Dictionary<string, string> { ["theftScore"] = "0.5" };
        Score(Act(ActionTypes.TakeItem, "cafe", "order_coffee", "waiter", props: cake)).Should().Be(0);
        Score(Act(ActionTypes.TakeItem, "kitchen", "find_briefcase", "waiter", KitchenTags, new() { ["theftScore"] = "0.8" }))
            .Should().BeGreaterThan(0, "the override lists the café zones only");
    }

    [Fact]
    public void OutsideItsHomeZones_ARoleGivesNothing()
    {
        Score(Act(ActionTypes.Linger, "street", "order_coffee", "waiter"))
            .Should().Be(Score(Act(ActionTypes.Linger, "street", "order_coffee", null)));
        Score(Act(ActionTypes.Linger, "cafe", "order_coffee", "waiter")).Should().Be(0);
    }

    [Fact]
    public void AConductor_PassesTheGates_AndTakesTheBriefcaseAlmostUnnoticed()
    {
        Score(Act(ActionTypes.DodgeFare, "station_gates", "catch_train", "conductor")).Should().Be(0);
        Score(Act(ActionTypes.DodgeFare, "station_gates", "catch_train", null)).Should().BeGreaterThan(0);
        Score(Act(ActionTypes.GiveItem, "platform", "hand_over", "conductor")).Should().BeApproximately(0.2, 1e-9);
    }

    [Fact]
    public void AnUnknownRoleOnARecord_IsJudgedAsThePlayer()
    {
        Score(Act(ActionTypes.EnterZone, "kitchen", "find_briefcase", "astronaut", KitchenTags))
            .Should().Be(Score(Act(ActionTypes.EnterZone, "kitchen", "find_briefcase", null, KitchenTags)));
    }

    [Fact]
    public void TheJudgementReplayedFromTheLog_IsTheOneMadeLive()
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig, 4);
        world.Run(5);
        var ctx = world.Context;
        ctx.State.Player.RoleId = "waiter";
        ctx.State.Player.ZoneId = "kitchen";
        ctx.RecordPlayerAction(ActionTypes.EnterZone, KitchenTags);
        ctx.RecordPlayerAction(ActionTypes.Unlock, properties: new Dictionary<string, string> { ["target"] = "kitchen_cabinet" });
        ctx.State.Player.ZoneId = "street";
        ctx.RecordPlayerAction(ActionTypes.OutOfRoleZone, properties: new Dictionary<string, string> { ["targetName"] = "waiter" });

        var live = events.OfType<AnomalyCommitted>().Select(a => a.Anomaly).ToList();
        live.Select(a => (a.ActionType, a.Score > 0)).Should().Equal(
            (ActionTypes.EnterZone, false), (ActionTypes.Unlock, true), (ActionTypes.OutOfRoleZone, true));
        live[0].PlainScore.Should().BeGreaterThan(0, "someone who saw the change still finds it strange");

        var replay = DreamJudge.Create(ctx.Config.Norms).EvaluateLog(ctx.Log, new ActionQuery { ActorId = ActorIds.Player },
            r => DreamJudge.ContextFor(r, ctx.Config, ctx.CurrentStep, id => id));
        replay.Results.Select(r => r.WeightedScore).Should().Equal(live.Where(a => a.Score > 0).Select(a => a.Score));
    }
}
