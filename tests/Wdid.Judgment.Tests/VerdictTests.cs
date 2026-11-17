using Wdid.Judgment;

namespace Wdid.Judgment.Tests;

/// <summary>The generic verdict pieces: a data-shaped rule, a scale of tiers, and a verdict over a window of a log.</summary>
public sealed class VerdictTests
{
    private static ActionRecord Record(long tick, string type, string[]? tags = null, Dictionary<string, string>? properties = null) =>
        ActionRecord.Create(tick, "world", type, tags: tags, properties: properties);

    private static VerdictScale Scale() => new(new[]
    {
        new VerdictTier("clean", 0.1, "Clean", "Nothing to say."),
        new VerdictTier("odd", 0.5, "Odd", "Something was off."),
        new VerdictTier("bad", null, "Bad", "Everything was off."),
    });

    [Fact]
    public void ActionMatchRule_ScoresEveryRecordOfItsType_AndNothingElse()
    {
        var rule = new ActionMatchRule<object?>("caught", "caught", 0.25, "Got caught");
        var log = new ActionLog();
        log.Append(Record(1, "caught"));
        log.Append(Record(2, "walked"));

        var hit = rule.Evaluate(new JudgmentInput<object?>(log.Records[0], log, null)).Single();
        var miss = rule.Evaluate(new JudgmentInput<object?>(log.Records[1], log, null));

        hit.Should().Match<JudgmentResult>(r => r.RuleId == "caught" && r.Score == 0.25 && r.Weight == 1 && r.Reason == "Got caught" && r.Tick == 1);
        miss.Should().BeEmpty();
    }

    [Fact]
    public void ActionMatchRule_CanRequireATag_AndScaleByAProperty()
    {
        var tagged = new ActionMatchRule<object?>("loud", "noise", 0.5, "Loud", requiredTag: "loud");
        var scaled = new ActionMatchRule<object?>("strength", "noise", 0.1, "Strong", scoreProperty: "strength");
        var log = new ActionLog();
        var quiet = Record(1, "noise", properties: new() { ["strength"] = "3" });
        var loud = Record(2, "noise", tags: new[] { "loud" });

        tagged.Evaluate(new JudgmentInput<object?>(quiet, log, null)).Should().BeEmpty();
        tagged.Evaluate(new JudgmentInput<object?>(loud, log, null)).Should().ContainSingle();
        scaled.Evaluate(new JudgmentInput<object?>(quiet, log, null)).Single().Score.Should().BeApproximately(0.3, 1e-9);
        scaled.Evaluate(new JudgmentInput<object?>(loud, log, null)).Should().BeEmpty("a missing property counts as 0");
    }

    [Theory]
    [InlineData(0.0, "clean")]
    [InlineData(0.0999, "clean")]
    [InlineData(0.1, "odd")] // a bound belongs to the tier above it
    [InlineData(0.49, "odd")]
    [InlineData(0.5, "bad")]
    [InlineData(1.0, "bad")]
    public void Scale_PutsAScoreIntoTheFirstTierItIsBelow(double score, string tier) =>
        Scale().TierFor(score).Id.Should().Be(tier);

    [Fact]
    public void Scale_RejectsTiersThatCannotWork()
    {
        var open = new VerdictTier("open", null, "t", "x");
        Action none = () => _ = new VerdictScale(Array.Empty<VerdictTier>());
        Action lastBounded = () => _ = new VerdictScale(new[] { new VerdictTier("a", 0.5, "t", "x") });
        Action missingBound = () => _ = new VerdictScale(new[] { new VerdictTier("a", null, "t", "x"), open });
        Action notRising = () => _ = new VerdictScale(new[] { new VerdictTier("a", 0.5, "t", "x"), new VerdictTier("b", 0.5, "t", "x"), open });
        Action duplicate = () => _ = new VerdictScale(new[] { new VerdictTier("open", 0.5, "t", "x"), open });

        none.Should().Throw<ArgumentException>();
        lastBounded.Should().Throw<ArgumentException>().WithMessage("*last*");
        missingBound.Should().Throw<ArgumentException>().WithMessage("*needs a bound*");
        notRising.Should().Throw<ArgumentException>().WithMessage("*higher bound*");
        duplicate.Should().Throw<ArgumentException>().WithMessage("*unique*");
    }

    [Fact]
    public void AVerdict_IsTheJudgedWindowOfALog_PutIntoWords()
    {
        var judge = new Judge<object?>(new[]
        {
            new ActionMatchRule<object?>("seen", "seen", 0.05, "Seen"),
            new ActionMatchRule<object?>("caught", "caught", 0.3, "Caught"),
        });
        var log = new ActionLog();
        for (var t = 0; t < 4; t++) log.Append(Record(t, "seen"));
        log.Append(Record(10, "caught"));
        log.Append(Record(11, "caught"));
        log.Append(Record(12, "caught"));
        log.Append(Record(13, "caught"));

        var early = Scale().Of(judge.EvaluateLog(log, new ActionQuery { FromTick = 0, ToTick = 9 }, _ => null));
        var late = Scale().Of(judge.EvaluateLog(log, new ActionQuery { FromTick = 10, ToTick = 20 }, _ => null));
        var nothing = Scale().Of(judge.EvaluateLog(log, new ActionQuery { FromTick = 50 }, _ => null));

        early.Tier.Id.Should().Be("odd");
        early.Score.Should().BeApproximately(0.2, 1e-9);
        early.Report.Results.Should().HaveCount(4).And.OnlyContain(r => r.RuleId == "seen");
        late.Tier.Id.Should().Be("bad");
        late.Score.Should().Be(1, "a sum is clamped to 1");
        nothing.Tier.Id.Should().Be("clean");
    }

    [Fact]
    public void Overall_IsTheMeanOfTheParts_OnTheSameScale()
    {
        var scale = Scale();
        Verdict Part(double score) => new(scale.TierFor(score), score, new JudgmentReport(new[] { JudgmentResult.Of("r", score, 1, "why", 0) }, score));

        var overall = scale.Overall(new[] { Part(0.0), Part(0.0), Part(0.9) })!;

        overall.Score.Should().BeApproximately(0.3, 1e-9);
        overall.Tier.Id.Should().Be("odd", "two clean layers and one bad one are not a clean descent");
        overall.Report.Results.Should().HaveCount(3);
        scale.Overall(Array.Empty<Verdict>()).Should().BeNull();
    }
}
