using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Judging;
using Wdid.Core.Layers;
using Wdid.Core.Randomness;
using Wdid.Core.Recording;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Tests.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Layers;

/// <summary>
/// S3b: every stay in a layer gets the dream's verdict, judged from that stay's part of the action log, and the verdict
/// travels down — a clean one starts the next layer calmer, a bad one stricter. The scenario tests are the numbers behind
/// "careful play pays off over three layers".
/// </summary>
public sealed class VerdictCarryTests
{
    private static readonly GameConfig Config = TestWorlds.DefaultConfig;
    private static readonly string[] Tiers = { "unnoticed", "curious", "wary", "disturbing" };

    private static LayerConfig Layer(int number) => Config.Layers!.Layers[number - 1];

    private static (World World, ScriptRunner Runner) Play(string script, ulong seed = 7, int layer = 1, string? carry = null)
    {
        var world = World.CreateNew(Config, seed, startLayer: layer, startCarry: carry);
        var path = script.Contains("smoke") ? RepoPaths.File("godot", "Tests", script) : RepoPaths.File("scripts", script);
        var runner = new ScriptRunner(world, CommandScript.Load(path));
        while (!runner.Done) { runner.BeforeTick(); world.Tick(); }
        return (world, runner);
    }

    private static LayerStay FirstStay(string script, int layer = 1, string? carry = null, ulong seed = 7) =>
        LayerReport.Stays(Play(script, seed, layer, carry).World)[0];

    // ---- the verdict itself

    [Fact]
    public void DefaultData_HasFourTiers_MildestFirst() =>
        DreamVerdict.Scale(Config)!.Tiers.Select(t => t.Id).Should().Equal(Tiers);

    [Theory]
    [InlineData("sneaky.json", "unnoticed")]          // careful: nothing seen
    [InlineData("smoke_script.json", "curious")]      // spotted, hides, recovers: never hostile
    [InlineData("human.json", "wary")]                // one hostile episode
    [InlineData("chaotic.json", "disturbing")]        // a collapse
    [InlineData("caught-then-careful.json", "disturbing")]
    public void EveryKindOfPlay_GetsItsTier(string script, string tier)
    {
        var stay = FirstStay(script);

        stay.Verdict!.Tier.Id.Should().Be(tier);
        stay.Verdict.Score.Should().BeInRange(0, 1);
    }

    /// <summary>Real players (playtest 2, replayed under today's data): the careful one is "curious", the normal one "wary".</summary>
    [Theory]
    [InlineData("careful", "curious")]
    [InlineData("normal", "wary")]
    [InlineData("rude", "disturbing")]
    public void RealPlaytestRuns_GetTheTierTheyDeserve(string run, string tier)
    {
        var recording = RunRecording.Load(RepoPaths.File("playtests", "2026-11-14", run + ".json"));
        var world = ReplayRunner.CreateLooseWorld(TestWorlds.WithoutPressure(Config), recording);
        var replay = new ReplayRunner(world, recording);
        while (!replay.Done) { replay.BeforeTick(); world.Tick(); }

        LayerReport.Current(world).Verdict!.Tier.Id.Should().Be(tier);
    }

    [Fact]
    public void AVerdict_OnlyJudgesItsOwnStay()
    {
        var world = World.CreateNew(Config, 7, startLayer: 2);
        foreach (var n in world.State.Npcs) n.Suspicion = 1f;
        world.State.Dream.AttackPressure = 100;
        world.Tick(); // a collapse in layer 2
        world.State.Mission.Completed = true;
        world.Enqueue(new DescendCommand());
        world.Tick();

        var stays = LayerReport.Stays(world);

        stays[0].Verdict!.Report.Results.Should().Contain(r => r.RuleId == "collapse");
        stays[0].Verdict!.Tier.Id.Should().NotBe("unnoticed");
        stays[1].Verdict!.Score.Should().Be(0, "nothing has happened in layer 3 yet");
        stays[1].Verdict!.Tier.Id.Should().Be("unnoticed");
        world.State.Layer.History[0].Verdict.Should().Be(stays[0].Verdict!.Tier.Id, "the stored verdict is the one a report computes");
        world.State.Layer.History[0].VerdictScore.Should().BeApproximately(stays[0].Verdict!.Score, 1e-9);
    }

    [Fact]
    public void DataWithoutVerdicts_HasNoVerdict_AndNothingCarries()
    {
        var world = World.CreateNew(Config with { Verdicts = null, Layers = Config.Layers! with { VerdictCarry = new Dictionary<string, VerdictCarryConfig>() } }, 7);
        world.State.Mission.Completed = true;
        world.Enqueue(new DescendCommand());
        world.Tick();

        world.State.Layer.Number.Should().Be(2);
        world.State.Layer.Carry.Should().BeNull();
        world.State.Npcs.Should().HaveCount(Config.Level.Npcs.Count + Layer(2).ExtraWatchers.Count);
        LayerReport.Stays(world).Should().OnlyContain(s => s.Verdict == null);
    }

    // ---- what a verdict does to the next layer

    [Fact]
    public void CleanVerdict_StartsTheNextLayerCalmer()
    {
        var carry = Config.Layers!.VerdictCarry["unnoticed"];
        var plain = LayerComposer.Compose(Config, 3);

        var calm = LayerComposer.Compose(Config, 3, "unnoticed");

        calm.Balance.Suspicion.Gain.Should().BeApproximately(plain.Balance.Suspicion.Gain * carry.SuspicionGainScale, 1e-6f).And.BeLessThan(plain.Balance.Suspicion.Gain);
        calm.Level.Npcs.Should().HaveCount(plain.Level.Npcs.Count - 1);
        calm.Level.Npcs.Select(n => n.Id).Should().NotContain(Layer(3).ExtraWatchers[^1].Id, "the last listed watcher is the one that stays away");
        calm.Balance.Perception.Should().Be(plain.Balance.Perception, "a verdict changes how the town feels about you, not what it can see");
        World.CreateNew(Config, 1, startLayer: 3, startCarry: "unnoticed").State.Npcs.Should().OnlyContain(n => n.Suspicion == 0);
    }

    [Fact]
    public void BadVerdict_StartsTheNextLayerStricter_OnEdgeAndWithAReserveWatcher()
    {
        var carry = Config.Layers!.VerdictCarry["disturbing"];
        var plain = LayerComposer.Compose(Config, 2);

        var strict = LayerComposer.Compose(Config, 2, "disturbing");
        var world = World.CreateNew(Config, 1, startLayer: 2, startCarry: "disturbing");

        strict.Balance.Suspicion.Gain.Should().BeGreaterThan(plain.Balance.Suspicion.Gain);
        strict.Level.Npcs.Should().HaveCount(plain.Level.Npcs.Count + 1);
        strict.Level.Npcs[^1].Id.Should().Be(Layer(2).ReserveWatchers[0].Id);
        world.State.Layer.Carry.Should().Be("disturbing");
        world.State.Npcs.Where(n => !world.Context.Lookup.Npcs[n.Id].Contact).Should().OnlyContain(n => n.Suspicion == carry.StartSuspicion);
        world.State.Npcs.Single(n => world.Context.Lookup.Npcs[n.Id].Contact).Suspicion.Should().Be(0);
        world.Tick();
        world.State.Dream.Tension.Should().BeGreaterThan(5, "starting suspicion is starting tension");
        world.State.Npcs.Should().OnlyContain(n => n.Mood == NpcMood.Friendly, "on edge, not yet staring");
    }

    [Fact]
    public void TheMiddleVerdict_ChangesNothing_AndNothingEverCarriesIntoTheFirstLayer()
    {
        var plain = LayerComposer.Compose(Config, 2);
        var curious = LayerComposer.Compose(Config, 2, "curious");

        curious.Balance.Should().Be(plain.Balance);
        curious.Level.Npcs.Select(n => n.Id).Should().Equal(plain.Level.Npcs.Select(n => n.Id));
        LayerComposer.Compose(Config, 2, "no_such_tier").Balance.Should().Be(plain.Balance);
        LayerComposer.Compose(Config, 1, "disturbing").Should().BeSameAs(Config, "layer 1 is the base balance whatever came before");
        World.CreateNew(Config, 1, startLayer: 1, startCarry: "disturbing").State.Layer.IsPristine.Should().BeTrue();
    }

    [Fact]
    public void Descending_CarriesTheVerdict_BeingThrownOutCarriesNothing()
    {
        var world = World.CreateNew(Config, 7, startLayer: 2);
        world.State.Mission.Completed = true;
        world.Enqueue(new DescendCommand());
        world.Tick();

        world.State.Layer.Carry.Should().Be("unnoticed");
        world.State.Npcs.Should().HaveCount(Config.Level.Npcs.Count + Layer(3).ExtraWatchers.Count - 1);
        world.Config.Balance.Suspicion.Gain.Should().BeLessThan(LayerComposer.Compose(Config, 3).Balance.Suspicion.Gain);

        TestWorlds.Collapse(world);
        TestWorlds.Collapse(world);

        world.Tick();

        world.State.Layer.Number.Should().Be(2);
        world.State.Layer.Carry.Should().BeNull("the layer above has forgotten you: no reward, no grudge");
        world.State.Npcs.Should().HaveCount(Config.Level.Npcs.Count + Layer(2).ExtraWatchers.Count);
        world.State.Npcs.Should().OnlyContain(n => n.Suspicion == 0);
        var thrownOut = world.State.Layer.History[^1];
        thrownOut.Should().Match<LayerVisit>(v => v.Layer == 3 && v.KickedOut && v.Carry == "unnoticed" && v.Verdict != "unnoticed");
    }

    [Fact]
    public void ALayerPlayedUnderACarry_SavesIt_AndALoadedWorldContinuesUnderIt()
    {
        var original = World.CreateNew(Config, 5, startLayer: 2, startCarry: "disturbing");
        original.Run(150);

        var json = WorldStateSerializer.Serialize(original.State);
        var loaded = new World(Config, WorldStateSerializer.Deserialize(json), new SplitMix64Random(0), new EventBus());

        json.Should().Contain("\"carry\":\"disturbing\"");
        loaded.Config.Balance.Suspicion.Gain.Should().Be(original.Config.Balance.Suspicion.Gain);
        loaded.Config.Level.Npcs.Should().HaveCount(original.Config.Level.Npcs.Count);
        original.Run(400);
        loaded.Run(400);
        WorldStateSerializer.Serialize(loaded.State).Should().Be(WorldStateSerializer.Serialize(original.State));
    }

    [Fact]
    public void ARunStartedUnderACarry_ReplaysExactly()
    {
        var world = World.CreateNew(Config, 7, startLayer: 2, startCarry: "wary");
        world.Recorder = new CommandRecorder(7, 2, "wary");
        var runner = new ScriptRunner(world, CommandScript.Load(RepoPaths.File("godot", "Tests", "smoke_script.json")));
        while (!runner.Done) { runner.BeforeTick(); world.Tick(); }
        var recording = RunRecording.Parse(world.Recorder.ToRecording(world, "test").ToJson());
        recording.StartCarry.Should().Be("wary");

        IReadOnlyList<string> Replay(RunRecording r)
        {
            var replayed = ReplayRunner.CreateWorld(Config, r);
            var replay = new ReplayRunner(replayed, r);
            while (!replay.Finished) { replay.BeforeTick(); replayed.Tick(); }
            return replay.Verify();
        }

        Replay(recording).Should().BeEmpty();
        Replay(recording with { StartCarry = null }).Should().NotBeEmpty("without the carry it is a calmer layer and another run");
    }

    // ---- the numbers: careful play pays off over the whole descent

    [Theory]
    [MemberData(nameof(ScriptedRunTests.SweptSeeds), MemberType = typeof(ScriptedRunTests))]
    public void TheCarefulDescent_IsUnnoticedInEveryLayer_AndEveryLayerStartsCalmerForIt(ulong seed)
    {
        var (world, runner) = Play("careful-layers.json", seed);
        runner.ShouldHaveNoRequiredTimeouts();

        var stays = LayerReport.Stays(world);

        stays.Select(s => s.Verdict!.Tier.Id).Should().Equal("unnoticed", "unnoticed", "unnoticed");
        stays.Select(s => s.Carry).Should().Equal(null, "unnoticed", "unnoticed");
        world.State.Npcs.Should().HaveCount(Config.Level.Npcs.Count + Layer(3).ExtraWatchers.Count - 1);
        world.State.Layer.History.Select(v => v.Verdict).Should().Equal("unnoticed", "unnoticed");
        LayerReport.Overall(world, stays)!.Tier.Id.Should().Be("unnoticed");
    }

    /// <summary>
    /// The layer-1 careful route, not adapted to the depth: after clean verdicts it still works in layer 3 (the waiter by
    /// the kitchen door stays away); after anything worse the same play is caught and the dream collapses.
    /// </summary>
    [Fact]
    public void TheSameCarefulRoute_InLayerThree_WorksAfterCleanVerdicts_AndIsCaughtOtherwise()
    {
        // (The route's hand-over spot is in the station guard's sight down here, so its "unseen" wait runs out and one
        // person sees the hand-over: still the mildest verdict.)
        var afterClean = FirstStay("sneaky.json", 3, "unnoticed");
        var afterCurious = FirstStay("sneaky.json", 3, "curious");
        var afterDisturbing = FirstStay("sneaky.json", 3, "disturbing");

        afterClean.Outcome.Should().Be(LayerOutcome.Completed);
        afterClean.Summary.HostileEpisodes.Should().Be(0);
        afterClean.Verdict!.Tier.Id.Should().Be("unnoticed");

        afterCurious.Summary.HostileEpisodes.Should().BeGreaterThanOrEqualTo(1);
        afterCurious.Summary.DreamCollapses.Should().BeGreaterThanOrEqualTo(1);
        afterCurious.Verdict!.Tier.Id.Should().Be("disturbing", "a collapse; the town then goes back to its places, so the run itself can still be finished");
        afterDisturbing.Summary.NoticedAnomalies.Should().BeGreaterThan(afterCurious.Summary.NoticedAnomalies);
        afterDisturbing.Verdict!.Score.Should().BeGreaterThanOrEqualTo(afterCurious.Verdict!.Score, "both are at the end of the scale");
    }

    /// <summary>
    /// The same play — the careful route as it is, and a player who is spotted, hides and recovers — never does better
    /// after a worse verdict: hostile episodes, collapses and the verdict's score do not fall along the scale.
    /// </summary>
    [Theory]
    [InlineData("sneaky.json", 2)]
    [InlineData("sneaky.json", 3)]
    [InlineData("smoke_script.json", 2)]
    [InlineData("smoke_script.json", 3)]
    public void AWorseHistory_NeverMakesTheSamePlayGoBetter(string script, int layer)
    {
        var stays = Tiers.Select(t => FirstStay(script, layer, t)).ToList();

        for (var i = 1; i < stays.Count; i++)
        {
            var (milder, worse) = (stays[i - 1], stays[i]);
            worse.Summary.HostileEpisodes.Should().BeGreaterThanOrEqualTo(milder.Summary.HostileEpisodes, $"after '{Tiers[i]}' vs '{Tiers[i - 1]}'");
            worse.Summary.DreamCollapses.Should().BeGreaterThanOrEqualTo(milder.Summary.DreamCollapses, $"after '{Tiers[i]}' vs '{Tiers[i - 1]}'");
            worse.Verdict!.Score.Should().BeGreaterThanOrEqualTo(milder.Verdict!.Score - 1e-9, $"after '{Tiers[i]}' vs '{Tiers[i - 1]}'");
        }

        stays[^1].Summary.HostileEpisodes.Should().BeGreaterThan(stays[0].Summary.HostileEpisodes, "the two ends of the scale must differ");
    }

    [Fact]
    public void ARecoveringPlayer_InLayerTwo_IsNeverChasedAfterACleanVerdict_AndCollapsesAfterABadOne()
    {
        var afterClean = FirstStay("smoke_script.json", 2, "unnoticed");
        var afterWary = FirstStay("smoke_script.json", 2, "wary");
        var deepAfterDisturbing = FirstStay("smoke_script.json", 3, "disturbing");

        afterClean.Should().Match<LayerStay>(s => s.Outcome == LayerOutcome.Completed && s.Summary.HostileEpisodes == 0 && s.Summary.DreamCollapses == 0);
        afterWary.Summary.HostileEpisodes.Should().BeGreaterThanOrEqualTo(1);
        afterWary.Summary.DreamCollapses.Should().BeGreaterThanOrEqualTo(1);
        afterWary.FirstHostileSeconds.Should().BeLessThan(10, "everyone starts on edge: the first run through the café is enough");
        deepAfterDisturbing.Outcome.Should().Be(LayerOutcome.KickedOut, "in layer 3, with a bad name, the same play is thrown out");
    }

    // ---- validator

    private static GameConfig WithCarry(string tier, VerdictCarryConfig carry)
    {
        var map = Config.Layers!.VerdictCarry.ToDictionary(kv => kv.Key, kv => kv.Value);
        map[tier] = carry;
        return Config with { Layers = Config.Layers with { VerdictCarry = map } };
    }

    private static GameConfig WithTiers(Func<List<VerdictTierConfig>, IEnumerable<VerdictTierConfig>> change) =>
        Config with { Verdicts = Config.Verdicts! with { Tiers = change(Config.Verdicts.Tiers.ToList()).ToList() } };

    private static IReadOnlyList<string> Errors(GameConfig config) => ConfigValidator.Validate(config);

    [Fact]
    public void VerdictCarry_MustNameRealTiers_WithSaneValues()
    {
        Errors(WithCarry("ecstatic", new VerdictCarryConfig())).Should().Contain(e => e.Contains("'ecstatic'") && e.Contains("no such verdict tier"));
        Errors(WithCarry("disturbing", new VerdictCarryConfig { SuspicionGainScale = 0, Watchers = 1, StartSuspicion = 0.15f })).Should().Contain(e => e.Contains("suspicionGainScale"));
        Errors(WithCarry("disturbing", new VerdictCarryConfig { SuspicionGainScale = 1.2f, Watchers = 1, StartSuspicion = Config.Balance.States.SuspiciousEnter }))
            .Should().Contain(e => e.Contains("startSuspicion") && e.Contains("on edge"));
        Errors(Config with { Verdicts = null }).Should().Contain(e => e.Contains("verdictCarry needs verdicts.json"));
    }

    [Fact]
    public void VerdictCarry_CannotAskForMoreWatchersThanALayerHas()
    {
        Errors(WithCarry("unnoticed", new VerdictCarryConfig { SuspicionGainScale = 0.85f, Watchers = -3 }))
            .Should().Contain(e => e.Contains("drops more than layer 2"));
        Errors(WithCarry("disturbing", new VerdictCarryConfig { SuspicionGainScale = 1.2f, StartSuspicion = 0.15f, Watchers = 2 }))
            .Should().Contain(e => e.Contains("reserveWatchers in layer 2")).And.Contain(e => e.Contains("reserveWatchers in layer 3"));
    }

    [Fact]
    public void AWorseVerdict_MayNeverBeRewarded()
    {
        Errors(WithCarry("disturbing", new VerdictCarryConfig { SuspicionGainScale = 1.0f, StartSuspicion = 0.15f, Watchers = 1 }))
            .Should().ContainSingle(e => e.Contains("'disturbing'") && e.Contains("never be rewarded"));
        Errors(WithCarry("curious", new VerdictCarryConfig { Watchers = -2 })).Should().Contain(e => e.Contains("'curious'") && e.Contains("milder verdict 'unnoticed'"));
        Errors(WithCarry("wary", new VerdictCarryConfig { SuspicionGainScale = 1.1f, StartSuspicion = 0.2f, Watchers = 1 }))
            .Should().Contain(e => e.Contains("'disturbing'"), "wary now starts higher than disturbing");
    }

    [Fact]
    public void ReserveWatchers_AreValidatedWithTheirLayer_AndTheFirstLayerHasNone()
    {
        GameConfig WithReserve(int number, NpcConfig npc)
        {
            var layers = Config.Layers!.Layers.ToList();
            layers[number - 1] = layers[number - 1] with { ReserveWatchers = new[] { npc } };
            return Config with { Layers = Config.Layers with { Layers = layers } };
        }

        Errors(WithReserve(3, TestWorlds.Npc("in_a_wall", 0, 0))).Should().Contain(e => e.Contains("layer 3") && e.Contains("'in_a_wall' starts on a non-walkable tile"));
        Errors(WithReserve(2, TestWorlds.Npc("queue_watcher", 12, 16))).Should().Contain(e => e.Contains("layer 2") && e.Contains("duplicate id 'queue_watcher'"));
        Errors(WithReserve(1, TestWorlds.Npc("spare", 12, 16))).Should().Contain(e => e.Contains("layer 1") && e.Contains("base balance"));
    }

    [Fact]
    public void VerdictTiers_MustRiseAndEndOpen_AndRulesMustScore()
    {
        Errors(WithTiers(t => t.Take(1))).Should().Contain(e => e.Contains("at least two tiers"));
        Errors(WithTiers(t => t.Select((x, i) => i == t.Count - 1 ? x with { Below = 0.9 } : x))).Should().Contain(e => e.Contains("last tier") && e.Contains("no 'below'"));
        Errors(WithTiers(t => t.Select((x, i) => i == 1 ? x with { Below = 0.05 } : x))).Should().Contain(e => e.Contains("'curious'") && e.Contains("higher than the tier before"));
        Errors(WithTiers(t => t.Select((x, i) => i == 0 ? x with { Below = null } : x))).Should().Contain(e => e.Contains("'unnoticed'") && e.Contains("needs 'below'"));
        Errors(WithTiers(t => t.Select((x, i) => i == 2 ? x with { Below = 1.5 } : x))).Should().Contain(e => e.Contains("at most 1"));
        Errors(WithTiers(t => t.Select((x, i) => i == 1 ? x with { Id = "unnoticed" } : x))).Should().Contain(e => e.Contains("unique id"));
        Errors(WithTiers(t => t.Select((x, i) => i == 1 ? x with { Title = "" } : x))).Should().Contain(e => e.Contains("title and a text"));

        var v = Config.Verdicts!;
        Errors(Config with { Verdicts = v with { Rules = Array.Empty<VerdictRuleConfig>() } }).Should().Contain(e => e.Contains("no rules"));
        Errors(Config with { Verdicts = v with { Rules = v.Rules.Select(r => r with { Score = 0 }).ToList() } }).Should().Contain(e => e.Contains("score") && e.Contains("> 0"));
        Errors(Config with { Verdicts = v with { Rules = v.Rules.Select(r => r with { Id = "same" }).ToList() } }).Should().Contain(e => e.Contains("unique id"));
        Errors(Config with { Verdicts = v with { Rules = v.Rules.Select(r => r with { Action = " " }).ToList() } }).Should().Contain(e => e.Contains("needs an action"));
    }

    [Fact]
    public void VerdictsFile_IsPartOfTheDataVersion_AndOptionalInAFolder()
    {
        var folder = Path.Combine(AppContext.BaseDirectory, "Data");
        string Read(string name) => File.ReadAllText(Path.Combine(folder, name));
        var withoutVerdicts = GameDataLoader.DataVersionOf(Read(GameDataLoader.BalanceFile), Read(GameDataLoader.NormsFile), Read(GameDataLoader.MissionFile),
            Read(GameDataLoader.LevelFile), (GameDataLoader.LayersFile, Read(GameDataLoader.LayersFile)));

        Config.DataVersion.Should().NotBe(withoutVerdicts, "changing a verdict rule changes what carries, so it must invalidate recordings");
        GameDataLoader.LoadFromDirectory(folder).Verdicts.Should().NotBeNull();
        GameDataLoader.LoadFromDirectory(RepoPaths.File("playtests", "2026-11-14", "data")).Verdicts.Should().BeNull("the snapshot predates verdicts");
    }
}
