using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Geometry;
using Wdid.Core.Hints;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;
using Wdid.Judgment;

namespace Wdid.Core.Tests.Hints;

/// <summary>
/// P2: a loss earns one line about what caused it — a riddle, then clearer, then plain — and nothing else is ever
/// explained. The chooser is tested on written logs (one story per cause), the blackout around it in the real world.
/// </summary>
public sealed class HintTests
{
    private static readonly GameConfig Config = TestWorlds.DefaultConfig;

    /// <summary>Writes the story of a run, one act per line, as the systems would log it.</summary>
    private sealed class Story
    {
        private int _anomalies;
        public ActionLog Log { get; } = new();

        public Story Did(string type, params (string Key, string Value)[] properties)
        {
            Log.Append(ActionRecord.Create(Log.Count, "player", type, properties: properties.ToDictionary(p => p.Key, p => p.Value)));
            return this;
        }

        /// <summary>A strange act, seen (or heard) by someone unless <paramref name="noticed"/> is false.</summary>
        public Story Strange(string type, double score = 0.9, bool noticed = true)
        {
            var id = $"{++_anomalies}";
            Did(type).Did(ActionTypes.Anomaly, ("anomalyId", id), ("action", type), ("score", score.ToString(System.Globalization.CultureInfo.InvariantCulture)));
            return noticed ? Did(ActionTypes.AnomalyNoticed, ("anomalyId", id), ("strength", "1")) : this;
        }

        public Story Hostile() => Did(ActionTypes.HostileEpisode);

        /// <summary>The dream collapses; returns the hint it gives ("cause step"), which is then on record.</summary>
        public string? Lose()
        {
            Did(ActionTypes.DreamCollapse);
            if (HintChooser.Choose(Config, Log) is not { } hint) return null;
            hint.Text.Should().Be(Config.Hints!.Causes[hint.Cause][hint.Step - 1]);
            Did(ActionTypes.Hint, ("cause", hint.Cause));
            return $"{hint.Cause} {hint.Step}";
        }
    }

    /// <summary>One way to lose per cause; the player hides in time in the others, so hiding is not what is missing.</summary>
    private static Story LoseBy(Story story, string cause) => cause switch
    {
        HintCauses.NeverHid => story.Strange(ActionTypes.Run).Hostile(),
        HintCauses.OutOfBreath => story.Strange(ActionTypes.Run).Hostile().Did(ActionTypes.Hide).Did(ActionTypes.OutOfBreath),
        HintCauses.BentInHearing => story.Strange(ActionTypes.Run, 0.2).Strange(ActionTypes.Bend).Hostile().Did(ActionTypes.Hide),
        HintCauses.NeverUniform => story.Strange(ActionTypes.EnterZone).Hostile().Did(ActionTypes.Hide),
        HintCauses.IgnoredBell => story.Strange(ActionTypes.IgnoreDuty).Hostile().Did(ActionTypes.Hide),
        HintCauses.SeenChanging => story.Strange(ActionTypes.ChangeClothes).Hostile().Did(ActionTypes.Hide),
        _ => throw new ArgumentOutOfRangeException(nameof(cause)),
    };

    public static TheoryData<string> Causes
    {
        get
        {
            var data = new TheoryData<string>();
            foreach (var cause in HintCauses.All) data.Add(cause);
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Causes))]
    public void EveryCause_IsNamedByTheLossItCaused(string cause) => LoseBy(new Story(), cause).Lose().Should().Be($"{cause} 1");

    [Theory]
    [InlineData(HintCauses.NeverHid)]
    [InlineData(HintCauses.BentInHearing)]
    [InlineData(HintCauses.NeverUniform)]
    [InlineData(HintCauses.IgnoredBell)]
    [InlineData(HintCauses.SeenChanging)]
    public void TheSameMistakeAgain_GetsAClearerLine_ThenThePlainOne_ThenThatCauseIsSilent(string cause)
    {
        var story = new Story();

        Enumerable.Range(0, 3).Select(_ => LoseBy(story, cause).Lose()).Should().Equal($"{cause} 1", $"{cause} 2", $"{cause} 3");
        LoseBy(story, cause).Lose().Should().BeNull("nothing is left to say about it");
    }

    [Theory]
    [InlineData(HintCauses.NeverHid, ActionTypes.Hide)]
    [InlineData(HintCauses.OutOfBreath, ActionTypes.Hide)]
    [InlineData(HintCauses.BentInHearing, ActionTypes.Unlock)]
    [InlineData(HintCauses.NeverUniform, ActionTypes.ChangeClothes)]
    [InlineData(HintCauses.IgnoredBell, ActionTypes.ServeDuty)]
    public void OnceThePlayerHasDoneTheThing_ItsHintsStop(string cause, string act)
    {
        var story = new Story();
        LoseBy(story, cause).Lose().Should().Be($"{cause} 1");

        story.Strange(ActionTypes.Run, 0.1).Hostile().Did(act);

        (LoseBy(story, cause).Lose() ?? "").Should().NotStartWith(cause);
    }

    [Theory]
    [InlineData(HintCauses.BentInHearing, ActionTypes.Bend)]
    [InlineData(HintCauses.SeenChanging, ActionTypes.ChangeClothes)]
    public void DoingItWithoutBeingNoticed_CountsAsLearnt(string cause, string act)
    {
        var story = new Story();
        LoseBy(story, cause).Lose().Should().Be($"{cause} 1");

        story.Strange(act, noticed: false);

        (LoseBy(story, cause).Lose() ?? "").Should().NotStartWith(cause);
    }

    [Fact]
    public void OnlyThisLossCounts_NotWhatHappenedBeforeTheOneBefore()
    {
        var story = new Story();
        LoseBy(story, HintCauses.IgnoredBell).Lose();

        LoseBy(story, HintCauses.OutOfBreath).Lose().Should().Be($"{HintCauses.OutOfBreath} 1", "the bell was the last loss's reason");
    }

    [Fact]
    public void HidingWhileNobodyHunts_IsNotHidingFromTheHunt() =>
        new Story().Did(ActionTypes.Hide).Strange(ActionTypes.Run).Hostile().Lose().Should().Be($"{HintCauses.NeverHid} 1");

    // ---- in the world

    private static readonly int SilentTicks = (int)MathF.Round(Config.Balance.Pressure.BlackoutSeconds / Config.Balance.Simulation.TickSeconds);
    private static readonly int HintTicks = (int)MathF.Round(Config.Hints!.Seconds / Config.Balance.Simulation.TickSeconds);

    private static int DarkTicks(World world)
    {
        var ticks = 0;
        for (; world.State.Dream.BlackoutRemaining > 0; ticks++) world.Tick();
        return ticks;
    }

    [Fact]
    public void ACollapse_SaysOneLine_ForThreeAndAHalfSeconds_AndTheSaveKeepsIt()
    {
        var (world, events) = TestWorlds.Create(Config, 7);
        TestWorlds.Collapse(world);

        var hint = events.OfType<DreamHint>().Should().ContainSingle().Subject;
        hint.Step.Should().Be(1);
        world.State.Dream.Hint.Should().Be(hint.Text);
        WorldStateSerializer.Deserialize(WorldStateSerializer.Serialize(world.State)).Dream.Hint.Should().Be(hint.Text);
        DarkTicks(world).Should().BeInRange(HintTicks - 1, HintTicks + 1);
        world.State.Dream.Hint.Should().BeNull();
    }

    [Fact]
    public void AKey_EndsTheHint_ButOnlyAfterASecondAndAHalf()
    {
        var (world, _) = TestWorlds.Create(Config, 7);
        TestWorlds.Collapse(world);

        world.Enqueue(new InteractCommand());
        world.Run(SilentTicks + 2);
        world.State.Dream.Hint.Should().NotBeNull("the key came too early: the line could not have been read");
        world.Enqueue(new MoveCommand(Vec2.Zero));
        world.Tick();
        world.State.Dream.Hint.Should().NotBeNull("letting go of a key is not pressing one");
        world.Enqueue(new InteractCommand());
        world.Tick();

        world.State.Dream.BlackoutRemaining.Should().Be(0);
        world.State.Dream.Hint.Should().BeNull();
    }

    [Fact]
    public void BeingThrownOut_IsOneLoss_AndItsHintStaysUpInTheNewLayer()
    {
        var bus = new EventBus();
        var hints = new List<DreamHint>();
        bus.Subscribe(e => { if (e is DreamHint h) hints.Add(h); });
        var world = World.CreateNew(Config, 7, bus, startLayer: 2);
        TestWorlds.Collapse(world);
        TestWorlds.Collapse(world);
        world.Tick();

        world.State.Layer.Number.Should().Be(1);
        hints.Should().HaveCount(2, "two collapses, the second of which also threw the player out");
        world.State.Dream.Hint.Should().Be(hints[1].Text);
        hints.Select(h => (h.Cause, h.Step)).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void WithoutLosses_OrWithoutHints_TheDreamSaysNothing()
    {
        var (world, events) = TestWorlds.Create(Config, 7);
        world.Run(400);
        events.OfType<DreamHint>().Should().BeEmpty();

        (world, events) = TestWorlds.Create(Config with { Hints = null }, 7);
        TestWorlds.Collapse(world);
        events.OfType<DreamHint>().Should().BeEmpty();
        DarkTicks(world).Should().BeInRange(SilentTicks - 1, SilentTicks + 1);
    }

    [Fact]
    public void HintData_NeedsEveryCause_AndNoOthers()
    {
        var hints = Config.Hints!;
        hints.Causes.Values.Should().OnlyContain(lines => lines.Count == 3, "a riddle, a clearer line, the plain rule");

        IReadOnlyList<string> Errors(HintsConfig h) => ConfigValidator.Validate(Config with { Hints = h });
        Errors(hints).Should().BeEmpty();
        Errors(hints with { Seconds = 1 }).Should().Contain(e => e.Contains("blackoutSeconds"));
        Errors(hints with { Causes = hints.Causes.Skip(1).ToDictionary(c => c.Key, c => c.Value) }).Should().Contain(e => e.Contains("no lines for cause"));
        Errors(hints with { Causes = new Dictionary<string, IReadOnlyList<string>>(hints.Causes) { ["bad_luck"] = new[] { "x" } } }).Should().Contain(e => e.Contains("unknown cause 'bad_luck'"));
        Errors(hints with { Causes = new Dictionary<string, IReadOnlyList<string>>(hints.Causes) { [HintCauses.NeverHid] = new[] { " " } } }).Should().Contain(e => e.Contains("none of them empty"));
    }
}
