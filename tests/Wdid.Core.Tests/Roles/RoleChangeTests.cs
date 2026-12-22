using Wdid.Core.Commands;
using Wdid.Core.Events;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Roles;

/// <summary>
/// Putting a uniform on and taking it off: only hidden at a uniform spot, it takes exactly the configured time, leaving the
/// spot cancels it, and whoever sees the spot when it completes sees the change — a heavy act that shocks a close witness
/// and lets it know the disguise (GDD-roles §4.2, acceptance criterion 3).
/// </summary>
public sealed class RoleChangeTests
{
    private static NpcState Npc(World world, string id) => world.State.Npcs.Single(n => n.Id == id);

    [Fact]
    public void Changing_TakesExactlyTheConfiguredTime()
    {
        var (world, events) = RoleWorlds.Create(RoleWorlds.Config());
        var ticks = RoleWorlds.ChangeTicks(world.Config);
        ticks.Should().Be(30, "1.5 s at 20 ticks per second");

        RoleWorlds.HideAndAskToChange(world);
        world.State.Player.IsChanging.Should().BeTrue();
        world.Run(ticks - 1);
        world.State.Player.RoleId.Should().BeNull("one tick is still missing");
        world.Tick();

        world.State.Player.RoleId.Should().Be("cook");
        world.State.Player.IsChanging.Should().BeFalse();
        events.OfType<RoleChanged>().Should().ContainSingle().Which.Should().Match<RoleChanged>(e => e.RoleId == "cook" && e.PreviousRoleId == null);
    }

    [Fact]
    public void ChangingAgain_AtAUniformSpot_TakesTheRoleOff()
    {
        var (world, events) = RoleWorlds.Create(RoleWorlds.Config());
        RoleWorlds.PutOn(world);

        world.Enqueue(new ChangeRoleCommand());
        world.Run(RoleWorlds.ChangeTicks(world.Config) + 1);

        world.State.Player.RoleId.Should().BeNull();
        events.OfType<RoleChanged>().Last().Should().Match<RoleChanged>(e => e.RoleId == null && e.PreviousRoleId == "cook");
    }

    [Fact]
    public void LeavingTheSpot_CancelsTheChange()
    {
        var (world, events) = RoleWorlds.Create(RoleWorlds.Config());
        RoleWorlds.HideAndAskToChange(world);
        world.Run(10);

        world.Enqueue(new HideCommand()); // leave
        world.Run(RoleWorlds.ChangeTicks(world.Config) + 5);

        world.State.Player.Hidden.Should().BeFalse();
        world.State.Player.RoleId.Should().BeNull();
        world.State.Player.IsChanging.Should().BeFalse();
        events.OfType<RoleChanged>().Should().BeEmpty();
        world.State.Log.Query(new Judgment.ActionQuery { ActionType = ActionTypes.ChangeClothes }).Should().BeEmpty();
    }

    [Fact]
    public void WithoutAUniform_OrNotHidden_NothingHappensButAClearAnswer()
    {
        var (world, events) = RoleWorlds.Create(RoleWorlds.Config());
        world.Enqueue(new ChangeRoleCommand()); // standing, not hidden
        world.Tick();
        world.Enqueue(new InteractCommand()); // E beside the uniform (the start is at the locker), still not hidden
        world.Tick();

        world.State.Player.Position = new Geometry.GridPos(7, 2).Center; // the bush: no uniform there
        world.Enqueue(new HideCommand());
        world.Tick();
        world.State.Player.HidingSpotId.Should().Be("bush");
        world.Enqueue(new ChangeRoleCommand());
        world.Run(RoleWorlds.ChangeTicks(world.Config) + 1);

        world.State.Player.RoleId.Should().BeNull();
        events.OfType<UniformRefused>().Select(h => h.Reason).Should().Equal(
            "Hide where a uniform lies to change into it.",
            "Not out here in the open — hide first (H), then change (E).",
            "There is no uniform here — this is only a place to hide.");
    }

    [Fact]
    public void DataWithoutRoles_IgnoresTheCommand()
    {
        var (world, events) = RoleWorlds.Create(RoleWorlds.Config() with { Roles = null });
        RoleWorlds.HideAndAskToChange(world);
        world.Run(40);

        world.State.Player.IsChanging.Should().BeFalse();
        world.State.Player.RoleId.Should().BeNull();
        events.OfType<HintShown>().Should().BeEmpty();
        events.OfType<UniformRefused>().Should().BeEmpty();
    }

    [Fact]
    public void ChangingInViewOfAnNpc_ShocksIt_AndItKnowsTheDisguise()
    {
        // The watcher looks down at the locker from 3 tiles; the other one stands below it, looking away.
        var config = RoleWorlds.Config(RoleWorlds.Watcher("watcher", 2, 1, 0, 1), RoleWorlds.Watcher("looks_away", 2, 6, 0, 1));
        var (world, events) = RoleWorlds.Create(config);
        var shock = world.Config.Balance.Suspicion.ShockSuspicion;

        RoleWorlds.PutOn(world);

        var watcher = Npc(world, "watcher");
        watcher.KnowsDisguise.Should().BeTrue();
        watcher.Suspicion.Should().BeGreaterThanOrEqualTo(shock, "changing clothes is a heavy act (0.8) seen clearly");
        events.OfType<AnomalyNoticed>().Should().ContainSingle(n => n.NpcId == "watcher" && n.Anomaly.ActionType == ActionTypes.ChangeClothes)
            .Which.Shocked.Should().BeTrue();
        events.OfType<RoleChanged>().Single().Witnesses.Should().Equal("watcher");

        var away = Npc(world, "looks_away");
        away.KnowsDisguise.Should().BeFalse("it never saw the change — an alarm spreads suspicion, not the truth");
        world.State.Player.RoleId.Should().Be("cook", "being seen does not stop the change");
    }

    [Fact]
    public void ChangingUnseen_CostsNothing()
    {
        var config = RoleWorlds.Config(RoleWorlds.Watcher("looks_away", 2, 1, 0, -1));
        var (world, events) = RoleWorlds.Create(config);

        RoleWorlds.PutOn(world);

        Npc(world, "looks_away").KnowsDisguise.Should().BeFalse();
        Npc(world, "looks_away").Suspicion.Should().Be(0);
        events.OfType<AnomalyNoticed>().Should().BeEmpty();
        events.OfType<RoleChanged>().Single().Witnesses.Should().BeEmpty();
    }

    [Fact]
    public void HidingDoesNotHideTheChange_ButNothingElse()
    {
        // While hidden the watcher does not see the player (perception), only the change itself.
        var config = RoleWorlds.Config(RoleWorlds.Watcher("watcher", 2, 1, 0, 1));
        var (world, _) = RoleWorlds.Create(config);
        RoleWorlds.HideAndAskToChange(world);
        world.Tick();

        Npc(world, "watcher").SeesPlayer.Should().BeFalse();
    }
}
