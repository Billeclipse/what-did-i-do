using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Layers;
using Wdid.Core.Simulation;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Roles;

/// <summary>
/// <see cref="RoleReadout"/>, what the role views draw (GDD-roles §7, R3): the worn role, the change in progress at its
/// uniform spot, the open request counting down, serving, how it ended, and who is real staff — all from Core.
/// </summary>
public sealed class RoleReadoutTests
{
    private static readonly NpcConfig Diner = RoleWorlds.Watcher("diner", 5, 5, 1, 0, alertness: 0.5f);
    private static readonly NpcConfig Chef = RoleWorlds.Watcher("chef", 8, 6, -1, 0, alertness: 0.5f);

    private static (World World, List<IWorldEvent> Events, RoleReadout Readout) Create(GameConfig config)
    {
        var (world, events) = RoleWorlds.Create(config);
        var readout = new RoleReadout(world);
        return (world, events, readout);
    }

    private static void Tick(World world, RoleReadout readout, int ticks = 1)
    {
        for (var i = 0; i < ticks; i++)
        {
            world.Tick();
            readout.Update();
        }
    }

    [Fact]
    public void WithoutARole_NothingIsShown()
    {
        var (world, _, readout) = Create(RoleWorlds.Config());
        Tick(world, readout);

        readout.Role.Should().BeNull();
        readout.Changing.Should().BeFalse();
        readout.RequesterIndex.Should().Be(-1);
        readout.ChangeProgress.Should().Be(0);
    }

    [Fact]
    public void AChange_FillsFromZeroToOne_AtTheUniformSpot_ThenTheRoleIsWorn()
    {
        var (world, _, readout) = Create(RoleWorlds.Config());
        world.Enqueue(new HideCommand());
        Tick(world, readout);
        world.Enqueue(new ChangeRoleCommand());
        Tick(world, readout);

        readout.Changing.Should().BeTrue();
        readout.ChangingTo!.Id.Should().Be("cook");
        readout.ChangeSpot.Should().Be(new Wdid.Core.Geometry.Vec2(RoleWorlds.LockerX + 0.5f, RoleWorlds.LockerY + 0.5f));
        var before = readout.ChangeProgress;
        Tick(world, readout, 10);
        readout.ChangeProgress.Should().BeGreaterThan(before);
        readout.ChangeProgress.Should().BeApproximately(before + (10 * world.TickSeconds / 1.5f), 1e-4f, "1.5 s for the whole change");

        Tick(world, readout, RoleWorlds.ChangeTicks(world.Config));
        readout.Changing.Should().BeFalse();
        readout.Role!.Id.Should().Be("cook");
        readout.ChangedTick.Should().BeGreaterThan(0);
    }

    [Fact]
    public void TakingTheUniformOff_ShowsAChangeToNoRole()
    {
        var (world, _, readout) = Create(RoleWorlds.Config());
        RoleWorlds.PutOn(world);
        world.Enqueue(new ChangeRoleCommand());
        Tick(world, readout, 2);

        readout.Changing.Should().BeTrue();
        readout.ChangingTo.Should().BeNull("taking a role off changes into nobody");
        readout.Role!.Id.Should().Be("cook", "until the change is done the old role is still worn");
    }

    [Fact]
    public void AnOpenRequest_CountsDownWithTheDutyTime_AndServingFillsUp()
    {
        var config = RoleWorlds.WithDuties(RoleWorlds.Config(Diner), seconds: 8f);
        var (world, events, readout) = Create(config);
        RoleWorlds.CookAt(world, events, 7, 5);
        readout.Update(events);

        readout.RequesterIndex.Should().Be(world.State.Npcs.FindIndex(n => n.Id == "diner"));
        readout.RequestTick.Should().Be(events.OfType<DutyRequested>().Single().Tick);
        readout.DutyRemaining.Should().Be(world.State.Player.DutyRemaining);
        readout.DutyLeft.Should().BeApproximately(world.State.Player.DutyRemaining / 8f, 1e-5f);
        readout.DutyAge.Should().BeApproximately(8f - world.State.Player.DutyRemaining, 1e-5f);

        Tick(world, readout, 20);
        readout.DutyLeft.Should().BeLessThan(1f);
        world.Enqueue(new MoveToCommand(6, 5, false));
        Tick(world, readout);
        for (var i = 0; i < 100 && (world.State.Player.AutoPath is not null || world.State.Player.IsMoving); i++) Tick(world, readout);
        world.Enqueue(new InteractCommand());
        Tick(world, readout, 6);
        readout.ServeProgress.Should().BeGreaterThan(0f).And.BeLessThan(1f);
    }

    [Fact]
    public void AnIgnoredRequest_IsRemembered_AsIgnored_FromWhom()
    {
        var config = RoleWorlds.WithDuties(RoleWorlds.Config(Diner), seconds: 2f);
        var (world, events, readout) = Create(config);
        RoleWorlds.CookAt(world, events, 7, 5);
        Tick(world, readout, 60);

        readout.RequesterIndex.Should().Be(-1);
        readout.DutyLeft.Should().Be(0);
        readout.ClosedTick.Should().Be(events.OfType<DutyClosed>().First().Tick);
        readout.ClosedServed.Should().BeFalse();
        readout.ClosedIndex.Should().Be(world.State.Npcs.FindIndex(n => n.Id == "diner"));
    }

    [Fact]
    public void RealStaff_WearTheirRolesUniform_OthersNone()
    {
        var config = RoleWorlds.WithDuties(RoleWorlds.Config(Diner, Chef), realStaff: new[] { "chef" });
        var (world, _, readout) = Create(config);

        readout.StaffRoleOf(world.State.Npcs.FindIndex(n => n.Id == "chef"))!.Id.Should().Be("cook");
        readout.StaffRoleOf(world.State.Npcs.FindIndex(n => n.Id == "diner")).Should().BeNull();
        readout.StaffRoleOf(99).Should().BeNull();
    }

    [Fact]
    public void ALayersOwnRealStaff_AreReadFromTheComposedConfig()
    {
        var config = TestWorlds.DefaultConfig;
        var deeper = LayerComposer.Compose(config, 2);
        var watcher = deeper.Roles!.Roles.Single(r => r.Id == "waiter").RealStaff
            .Except(config.Roles!.Roles.Single(r => r.Id == "waiter").RealStaff).Should().ContainSingle().Subject;

        var below = World.CreateNew(config, 7, startLayer: 2, startCarry: "disturbing"); // the reserve watcher comes with a bad verdict
        var readout = new RoleReadout(below);
        var npcs = below.State.Npcs;
        npcs.Should().Contain(n => n.Id == watcher);
        for (var i = 0; i < npcs.Count; i++)
        {
            var expected = below.Config.Roles!.Roles.FirstOrDefault(r => r.RealStaff.Contains(npcs[i].Id));
            readout.StaffRoleOf(i).Should().BeSameAs(expected, npcs[i].Id);
        }

        readout.StaffRoleOf(npcs.FindIndex(n => n.Id == watcher))!.Id.Should().Be("waiter");
        readout.StaffRoleOf(-1).Should().BeNull();
    }

    [Fact]
    public void Update_OnAnOrdinaryTick_AllocatesNothing()
    {
        var config = RoleWorlds.WithDuties(RoleWorlds.Config(Diner, Chef), realStaff: new[] { "chef" });
        var (world, events, readout) = Create(config);
        RoleWorlds.CookAt(world, events, 7, 5);
        readout.Update(Array.Empty<IWorldEvent>());

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) readout.Update(Array.Empty<IWorldEvent>());
        (GC.GetAllocatedBytesForCurrentThread() - before).Should().Be(0);
    }
}
