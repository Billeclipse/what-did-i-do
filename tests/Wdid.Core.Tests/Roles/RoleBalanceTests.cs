using Wdid.Core.Events;
using Wdid.Core.Layers;
using Wdid.Core.Scripting;
using Wdid.Core.Simulation;
using Wdid.Core.Summary;
using Wdid.Core.Tests.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Roles;

/// <summary>
/// The role scripts as balance targets (GDD-roles §5, acceptance criteria 1, 2 and 7) on the swept seeds: a role is worth
/// wearing, careful but not free, and wearing one carelessly still turns the café hostile within a minute.
/// </summary>
public sealed class RoleBalanceTests
{
    private static (World World, List<IWorldEvent> Events, ScriptRunner Runner) Play(string script, ulong seed)
    {
        var (world, events) = TestWorlds.Create(TestWorlds.DefaultConfig, seed);
        var runner = new ScriptRunner(world, CommandScript.Load(RepoPaths.File("scripts", script)));
        while (!runner.Done) { runner.BeforeTick(); world.Tick(); }
        runner.ShouldHaveNoRequiredTimeouts();
        return (world, events, runner);
    }

    private static LevelSummary Summary(World world) => LevelSummaryBuilder.Build(world.Config, world.State.Log, world.State.Tick);

    /// <summary>Criterion 1: careful with a role, layer 1 is done within 42 s, never hostile, and every duty is served.</summary>
    [Theory]
    [MemberData(nameof(ScriptedRunTests.SweptSeeds), MemberType = typeof(ScriptedRunTests))]
    public void CarefulWithARole_FinishesLayerOneWithin42Seconds_WithoutHostility(ulong seed)
    {
        var (world, events, _) = Play("careful-role.json", seed);

        var done = events.OfType<MissionCompleted>().Should().ContainSingle().Subject;
        (done.Tick * world.TickSeconds).Should().BeLessThanOrEqualTo(42f);
        events.OfType<DreamTurnedHostile>().Should().BeEmpty();
        world.State.Dream.Collapses.Should().Be(0);
        var summary = Summary(world);
        summary.RolesWorn.Should().Equal("waiter");
        summary.DutiesServed.Should().BeGreaterThanOrEqualTo(1, "the role has a cost: a guest asks on the way through the café");
        summary.DutiesMissed.Should().Be(0);
    }

    /// <summary>Criterion 2: a role worn carelessly (running, stealing in view, ignoring guests) still turns hostile within a minute.</summary>
    [Theory]
    [MemberData(nameof(ScriptedRunTests.SweptSeeds), MemberType = typeof(ScriptedRunTests))]
    public void ChaoticWithARole_TurnsHostileWithinAMinute(ulong seed)
    {
        var (world, events, _) = Play("chaotic-role.json", seed);

        var firstHostile = events.OfType<DreamTurnedHostile>().FirstOrDefault();
        firstHostile.Should().NotBeNull();
        (firstHostile!.Tick * world.TickSeconds).Should().BeLessThanOrEqualTo(60f);
        Summary(world).DutiesMissed.Should().BeGreaterThanOrEqualTo(1);
    }

    /// <summary>Criterion 7: careful with roles through all three layers: the dream is won with at most one hostile episode.</summary>
    [Theory]
    [MemberData(nameof(ScriptedRunTests.SweptSeeds), MemberType = typeof(ScriptedRunTests))]
    public void CarefulWithRoles_GoesThroughThreeLayers_WithAtMostOneHostileEpisode(ulong seed)
    {
        var (world, events, runner) = Play("careful-role-layers.json", seed);

        runner.KickedOut.Should().BeFalse();
        world.DreamWon.Should().BeTrue();
        events.OfType<MissionCompleted>().Should().HaveCount(3);
        world.State.Dream.HostileEpisodes.Should().BeLessThanOrEqualTo(1);
        LayerReport.Stays(world).Should().OnlyContain(s => s.Summary.RolesWorn.Count > 0, "a role is worn in every layer");
    }
}
