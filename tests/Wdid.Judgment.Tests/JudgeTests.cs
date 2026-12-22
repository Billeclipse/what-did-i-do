using Wdid.Judgment;

namespace Wdid.Judgment.Tests;

public sealed class JudgeTests
{
    /// <summary>Context for tests: a weight per rule id.</summary>
    private sealed record TestContext(double Weight);

    private sealed class FixedRule : IJudgmentRule<TestContext>
    {
        private readonly string _action;
        private readonly double _score;

        public FixedRule(string id, string action, double score)
        {
            RuleId = id;
            _action = action;
            _score = score;
        }

        public string RuleId { get; }

        public IEnumerable<JudgmentResult> Evaluate(JudgmentInput<TestContext> input)
        {
            if (input.Action.ActionType == _action)
                yield return JudgmentResult.Of(RuleId, _score, input.Context.Weight, $"{RuleId} saw {_action}", input.Action.Tick);
        }
    }

    /// <summary>Window rule: fires when the actor did the same action 3 times in the last 10 ticks.</summary>
    private sealed class RepeatRule : IJudgmentRule<TestContext>
    {
        public string RuleId => "repeat";

        public IEnumerable<JudgmentResult> Evaluate(JudgmentInput<TestContext> input)
        {
            var a = input.Action;
            var recent = input.History.Query(new ActionQuery
            {
                FromTick = a.Tick - 10, ToTick = a.Tick, ActorId = a.ActorId, ActionType = a.ActionType,
            });
            if (recent.Count >= 3) yield return JudgmentResult.Of(RuleId, 1, 1, "kept doing it", a.Tick);
        }
    }

    private static readonly ActionRecord Run = ActionRecord.Create(1, "player", "run");

    [Theory]
    [InlineData(JudgmentAggregation.Sum, 0.7)]
    [InlineData(JudgmentAggregation.Max, 0.4)]
    [InlineData(JudgmentAggregation.NoisyOr, 0.58)]
    public void Evaluate_AggregatesWeightedScores(JudgmentAggregation aggregation, double expected)
    {
        var judge = new Judge<TestContext>(new IJudgmentRule<TestContext>[]
        {
            new FixedRule("a", "run", 0.3), new FixedRule("b", "run", 0.4), new FixedRule("c", "jump", 0.9),
        }, aggregation);

        var report = judge.Evaluate(Run, new ActionLog(), new TestContext(1));

        report.Results.Select(r => r.RuleId).Should().Equal("a", "b");
        report.Total.Should().BeApproximately(expected, 1e-9);
        report.Strongest!.RuleId.Should().Be("b");
    }

    [Fact]
    public void Evaluate_ContextWeightScalesAndZeroWeightDropsResults()
    {
        var judge = new Judge<TestContext>(new[] { new FixedRule("a", "run", 0.5) });

        judge.Evaluate(Run, new ActionLog(), new TestContext(1.5)).Total.Should().BeApproximately(0.75, 1e-9);
        var silent = judge.Evaluate(Run, new ActionLog(), new TestContext(0));
        silent.HasFindings.Should().BeFalse();
        silent.Total.Should().Be(0);
    }

    [Fact]
    public void Sum_IsClampedToOne()
    {
        var judge = new Judge<TestContext>(new[] { new FixedRule("a", "run", 0.8), new FixedRule("b", "run", 0.8) });

        judge.Evaluate(Run, new ActionLog(), new TestContext(1)).Total.Should().Be(1);
    }

    [Fact]
    public void WindowRule_UsesHistory()
    {
        var log = new ActionLog();
        var judge = new Judge<TestContext>(new[] { new RepeatRule() });
        JudgmentReport last = JudgmentReport.Empty;
        for (var t = 0; t < 3; t++)
        {
            var rec = ActionRecord.Create(t * 2, "player", "jump");
            log.Append(rec);
            last = judge.Evaluate(rec, log, new TestContext(1));
            if (t < 2) last.HasFindings.Should().BeFalse();
        }

        last.HasFindings.Should().BeTrue();
        last.Strongest!.Reason.Should().Be("kept doing it");
    }

    [Fact]
    public void EvaluateLog_RebuildsContextPerRecord()
    {
        var log = new ActionLog();
        log.Append(ActionRecord.Create(1, "player", "run"));
        log.Append(ActionRecord.Create(2, "player", "run"));
        var judge = new Judge<TestContext>(new[] { new FixedRule("a", "run", 0.5) }, JudgmentAggregation.Max);

        var report = judge.EvaluateLog(log, ActionQuery.All, r => new TestContext(r.Tick == 2 ? 1 : 0.2));

        report.Results.Should().HaveCount(2);
        report.Total.Should().BeApproximately(0.5, 1e-9);
    }

    [Fact]
    public void DuplicateRuleIds_AreRejected()
    {
        var act = () => new Judge<TestContext>(new[] { new FixedRule("a", "run", 1), new FixedRule("a", "jump", 1) });

        act.Should().Throw<ArgumentException>();
    }
}
