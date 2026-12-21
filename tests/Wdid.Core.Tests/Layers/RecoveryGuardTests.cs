using Wdid.Core.Config;
using Wdid.Core.Layers;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Layers;

/// <summary>
/// Guards against tuning that quietly turns the descent into a wall. <see cref="VerdictCarryTests"/> checks that a worse
/// history is never easier; these check that it is still winnable: careful play finishes layer 3 after a middling
/// verdict, and a player caught once in layer 1 who then plays carefully recovers instead of spiralling.
/// Both use the route of <c>careful-layers.json</c>, so the scenario is one file whatever the guard.
/// </summary>
public sealed class RecoveryGuardTests
{
    private static readonly GameConfig Config = TestWorlds.DefaultConfig;

    /// <summary>The steps of <c>careful-layers.json</c> from its "LAYER n" note on (that layer and everything after it).</summary>
    private static IReadOnlyList<ScriptStep> CarefulFrom(int layer)
    {
        var steps = CommandScript.Load(RepoPaths.File("scripts", "careful-layers.json")).Steps;
        var start = steps.ToList().FindIndex(s => s.Do == "note" && s.Text?.StartsWith($"LAYER {layer} ", StringComparison.Ordinal) == true);
        start.Should().BeGreaterThanOrEqualTo(0, $"careful-layers.json marks where layer {layer} begins with a 'LAYER {layer}' note");
        return steps.Skip(start).ToList();
    }

    /// <summary>
    /// The same route for a player with a bad name: they are seen at the cabinet, and a chase no longer lets a step finish
    /// (P1), so after each theft they run for the phone booth and calm the dream; found there, they run on behind the kiosk.
    /// That costs them the quiet moment for the hand-over, so waiting to be unseen may run out.
    /// </summary>
    private static IEnumerable<ScriptStep> LyingLowAfterTheTheft(IEnumerable<ScriptStep> steps)
    {
        foreach (var step in steps)
        {
            yield return step.Wait == "unseen" ? step with { Optional = true } : step;
            if (step is not { Wait: "step", Value: "leave_quietly" }) continue;
            yield return new ScriptStep { Do = "autoMiniGames", Mode = "win" };
            yield return new ScriptStep { Do = "moveTo", X = 24, Y = 14, Run = true };
            yield return new ScriptStep { Wait = "arrived", Timeout = 30 };
            yield return new ScriptStep { Do = "enterHiding" };
            yield return new ScriptStep { Wait = "hidden", Timeout = 5 };
            yield return new ScriptStep { Wait = "notHidden", Timeout = 180, Unless = "allFriendly" }; // found
            yield return new ScriptStep { Do = "moveTo", X = 31, Y = 8, Run = true, Unless = "allFriendly" };
            yield return new ScriptStep { Wait = "arrived", Timeout = 30, Unless = "allFriendly" };
            yield return new ScriptStep { Do = "enterHiding", Unless = "allFriendly" };
            yield return new ScriptStep { Wait = "allFriendly", Timeout = 180 };
            yield return new ScriptStep { Do = "autoMiniGames", Mode = "off" };
            yield return new ScriptStep { Do = "leaveHiding" };
            yield return new ScriptStep { Wait = "notHidden", Timeout = 5 };
        }
    }

    private static (World World, ScriptRunner Runner) Play(CommandScript script, ulong seed, int layer = 1, string? carry = null)
    {
        var world = World.CreateNew(Config, seed, startLayer: layer, startCarry: carry);
        var runner = new ScriptRunner(world, script);
        while (!runner.Done) { runner.BeforeTick(); world.Tick(); }
        return (world, runner);
    }

    [Theory]
    [InlineData("curious", 1UL)]
    [InlineData("curious", 7UL)]
    [InlineData("wary", 1UL)]
    [InlineData("wary", 7UL)]
    public void CarefulPlay_FinishesLayerThree_AfterAMiddlingVerdict(string carry, ulong seed)
    {
        var script = new CommandScript { Name = "careful-layer-3", MaxSeconds = 400, Steps = CarefulFrom(3) };

        var (world, runner) = Play(script, seed, layer: 3, carry: carry);

        runner.ShouldHaveNoRequiredTimeouts();
        runner.KickedOut.Should().BeFalse($"after '{carry}' careful play must still get through layer 3");
        world.DreamWon.Should().BeTrue();
        var stay = LayerReport.Stays(world).Single();
        stay.Carry.Should().Be(carry);
        stay.Outcome.Should().Be(LayerOutcome.Completed);
    }

    [Theory]
    [MemberData(nameof(ScriptedRunTests.SweptSeeds), MemberType = typeof(ScriptedRunTests))]
    public void CaughtOnceInLayerOne_ThenCareful_Recovers_WithoutASecondCollapse(ulong seed)
    {
        // Layer 1: careless until the dream collapses, careful after (the death-spiral scenario of S1); then the careful route down.
        var caught = CommandScript.Load(RepoPaths.File("scripts", "caught-then-careful.json")).Steps;
        var steps = caught
            .Append(new ScriptStep { Do = "descend" })
            .Append(new ScriptStep { Wait = "layer", Count = 2, Timeout = 5 })
            .Concat(LyingLowAfterTheTheft(CarefulFrom(2)))
            .ToList();
        var script = new CommandScript { Name = "caught-once-then-careful-layers", MaxSeconds = 900, Steps = steps };

        var (world, runner) = Play(script, seed);
        var stays = LayerReport.Stays(world);

        runner.ShouldHaveNoRequiredTimeouts();
        stays[0].Summary.DreamCollapses.Should().Be(1, "caught once in layer 1");
        stays[0].Verdict!.Tier.Id.Should().Be("disturbing", "a collapse is the worst verdict: layer 2 starts at its strictest");
        stays[1].Layer.Should().Be(2);
        stays[1].Outcome.Should().Be(LayerOutcome.Completed, "layer 2 must be finishable after the worst verdict");
        stays[1].Summary.DreamCollapses.Should().Be(0, "careful play after one collapse must not spiral into a second");
        stays.Should().NotContain(s => s.Outcome == LayerOutcome.KickedOut);
        world.DreamWon.Should().BeTrue();
    }
}
