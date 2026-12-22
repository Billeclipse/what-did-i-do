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

    /// <summary>
    /// The careful player without a role on careful-role's own station routing and hand-over timing: still never hostile,
    /// and the waiter's route beats it by at least 10 s (what the role itself saves, not the routing).
    /// </summary>
    [Theory]
    [MemberData(nameof(ScriptedRunTests.SweptSeeds), MemberType = typeof(ScriptedRunTests))]
    public void CarefulRouted_WithoutARole_IsSafeButSlowerThanCarefulRole(ulong seed)
    {
        var (world, events, _) = Play("careful-routed.json", seed);
        var (roleWorld, roleEvents, _) = Play("careful-role.json", seed);

        var done = events.OfType<MissionCompleted>().Should().ContainSingle().Subject.Tick * world.TickSeconds;
        var roleDone = roleEvents.OfType<MissionCompleted>().Single().Tick * roleWorld.TickSeconds;
        events.OfType<DreamTurnedHostile>().Should().BeEmpty();
        Summary(world).RolesWorn.Should().BeEmpty();
        (done - roleDone).Should().BeGreaterThanOrEqualTo(10f, "the apron, not the routing, saves the queue and the long way round");
    }

    /// <summary>
    /// The conductor in use: changed unseen at the layer-1 uniform spot, through the gate without a ticket (the role's free
    /// pass, noticed by nobody), at least one passenger served, the dream never hostile.
    /// </summary>
    [Theory]
    [MemberData(nameof(ScriptedRunTests.SweptSeeds), MemberType = typeof(ScriptedRunTests))]
    public void ConductorRole_ServesAPassenger_AndFinishesWithoutHostility(ulong seed)
    {
        var (world, events, _) = Play("conductor-role.json", seed);

        events.OfType<MissionCompleted>().Should().ContainSingle();
        events.OfType<DreamTurnedHostile>().Should().BeEmpty();
        events.OfType<RoleChanged>().Should().ContainSingle(e => e.RoleId == "conductor").Which.Witnesses.Should().BeEmpty();
        world.State.Player.TicketChecked.Should().BeFalse("the conductor walks through the gate without showing a ticket");
        var dodge = events.OfType<AnomalyCommitted>().Should().ContainSingle(a => a.Anomaly.ActionType == ActionTypes.DodgeFare).Subject.Anomaly;
        events.OfType<AnomalyNoticed>().Should().NotContain(n => n.Anomaly == dodge, "for a conductor the gate is normal");
        var summary = Summary(world);
        summary.RolesWorn.Should().Equal("conductor");
        summary.DutiesServed.Should().BeGreaterThanOrEqualTo(1);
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
