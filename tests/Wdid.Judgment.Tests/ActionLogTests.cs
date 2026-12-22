using Wdid.Judgment;

namespace Wdid.Judgment.Tests;

public sealed class ActionLogTests
{
    private static ActionLog SampleLog()
    {
        var log = new ActionLog();
        log.Append(ActionRecord.Create(1, "player", "run", "cafe", tags: new[] { "loud" }));
        log.Append(ActionRecord.Create(5, "npc_1", "talk", "cafe"));
        log.Append(ActionRecord.Create(5, "player", "jump", "park", tags: new[] { "loud", "furniture" }));
        log.Append(ActionRecord.Create(10, "player", "take_item", "kitchen"));
        log.Append(ActionRecord.Create(20, "world", "hostile"));
        return log;
    }

    [Fact]
    public void Window_IsInclusiveOnBothEnds()
    {
        var log = SampleLog();

        log.Window(5, 10).Select(r => r.ActionType).Should().Equal("talk", "jump", "take_item");
        log.Window(11, 19).Should().BeEmpty();
    }

    [Fact]
    public void Query_ByActorTagAndCombination()
    {
        var log = SampleLog();

        log.ByActor("player").Should().HaveCount(3);
        log.ByTag("loud").Select(r => r.Tick).Should().Equal(1L, 5L);
        log.Query(new ActionQuery { ActorId = "player", Tag = "furniture", ZoneId = "park" }).Should().ContainSingle()
            .Which.ActionType.Should().Be("jump");
        log.Query(ActionQuery.All).Should().HaveCount(5);
    }

    [Fact]
    public void Append_RejectsTicksGoingBackwards()
    {
        var log = SampleLog();

        var act = () => log.Append(ActionRecord.Create(3, "player", "run"));

        act.Should().Throw<ArgumentException>();
        log.Count.Should().Be(5);
    }

    [Fact]
    public void Query_FromTickBeyondEnd_IsEmpty()
    {
        SampleLog().Query(new ActionQuery { FromTick = 1000 }).Should().BeEmpty();
        new ActionLog().Window(0, 10).Should().BeEmpty();
    }

    [Fact]
    public void Record_ReadsNumericPropertiesInvariantly()
    {
        var record = ActionRecord.Create(0, "p", "take_item",
            properties: new Dictionary<string, string> { ["value"] = "0.75" });

        record.GetNumber("value").Should().Be(0.75);
        record.GetNumber("missing", 2).Should().Be(2);
        record.Get("missing").Should().BeNull();
    }
}
