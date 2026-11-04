using Wdid.Core.Config;
using Wdid.Core.Judging;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;
using Wdid.Judgment;

namespace Wdid.Core.Tests.Judging;

public sealed class NormRuleTests
{
    private static readonly GameConfig Config = TestWorlds.DefaultConfig;
    private static MissionStepConfig Step(string id) => Config.Mission.Steps.Single(s => s.Id == id);
    private static ZoneConfig Zone(string id) => Config.Level.Zones.Single(z => z.Id == id);
    private static DreamContext Ctx(string step, string zone) => new(Step(step), Zone(zone), x => x);
    private static Judge<DreamContext> Judge => DreamJudge.Create(Config.Norms);

    private static ActionRecord Action(string type, string zone, string[]? tags = null, Dictionary<string, string>? props = null) =>
        ActionRecord.Create(10, ActorIds.Player, type, zone, tags: tags, properties: props);

    [Fact]
    public void RunningInTheCafe_DuringOrderStep_HasReadableReason()
    {
        var report = Judge.Evaluate(Action(ActionTypes.Run, "cafe"), new ActionLog(), Ctx("order_coffee", "cafe"));

        report.Results.Should().ContainSingle();
        report.Strongest!.Reason.Should().Be("Ran through a quiet café (×0.6)");
        report.Total.Should().BeApproximately(0.6, 1e-9);
    }

    [Fact]
    public void RunningForTheTrain_IsNormal()
    {
        Judge.Evaluate(Action(ActionTypes.Run, "station"), new ActionLog(), Ctx("catch_train", "station")).HasFindings.Should().BeFalse();
    }

    [Fact]
    public void ZoneWeight_ScalesScore()
    {
        var park = Judge.Evaluate(Action(ActionTypes.Run, "park"), new ActionLog(), Ctx("order_coffee", "park"));

        park.Total.Should().BeApproximately(0.5 * 0.35, 1e-9);
    }

    [Fact]
    public void JumpOverBarrier_UsesStrongestEntryOnly()
    {
        var report = Judge.Evaluate(Action(ActionTypes.Jump, "station", new[] { WellKnownTags.OverBarrier }), new ActionLog(),
            Ctx("catch_train", "station"));

        report.Results.Should().ContainSingle().Which.Reason.Should().StartWith("Jumped over the ticket barrier");
        report.Total.Should().BeApproximately(0.8, 1e-9);
    }

    [Fact]
    public void RestrictedZone_OnlyCountsInRestrictedZones()
    {
        Judge.Evaluate(Action(ActionTypes.EnterZone, "kitchen"), new ActionLog(), Ctx("find_briefcase", "kitchen")).HasFindings.Should().BeTrue();
        Judge.Evaluate(Action(ActionTypes.EnterZone, "cafe"), new ActionLog(), Ctx("find_briefcase", "cafe")).HasFindings.Should().BeFalse();
    }

    [Fact]
    public void Theft_ReadsScoreFromActionProperty()
    {
        var props = new Dictionary<string, string> { ["theftScore"] = "0.5", ["targetName"] = "slice of cake" };

        var report = Judge.Evaluate(Action(ActionTypes.TakeItem, "cafe", props: props), new ActionLog(), Ctx("order_coffee", "cafe"));

        report.Strongest!.Reason.Should().Be("Took the slice of cake (×0.5)");
        report.Strongest.Get(NormRule.NoticeKey).Should().Be("Someone saw you take the slice of cake");
    }

    [Fact]
    public void FreeItems_AreNotAnomalies()
    {
        var props = new Dictionary<string, string> { ["theftScore"] = "0" };

        Judge.Evaluate(Action(ActionTypes.TakeItem, "street", props: props), new ActionLog(), Ctx("order_coffee", "street"))
            .HasFindings.Should().BeFalse();
    }

    [Fact]
    public void ContextIsRebuiltFromTheRecord()
    {
        var record = Action(ActionTypes.Run, "cafe", props: new Dictionary<string, string> { ["step"] = "catch_train" });

        var context = DreamJudge.ContextFor(record, Config, Step("order_coffee"), x => x);

        context.Step.Id.Should().Be("catch_train");
        context.Zone!.Id.Should().Be("cafe");
    }
}
