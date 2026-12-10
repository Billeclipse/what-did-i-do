using System.Text.Json;
using Wdid.Core.Commands;
using Wdid.Core.Config;
using Wdid.Core.Events;
using Wdid.Core.Randomness;
using Wdid.Core.Simulation;
using Wdid.Core.Systems;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Roles;

/// <summary>
/// A role is part of the saved state, the step-start snapshot and the recording format; without one, saves look exactly as
/// they did before roles existed (acceptance criteria 6 and 8).
/// </summary>
public sealed class RoleStateTests
{
    private static readonly string[] RoleKeys = { "roleId", "changingTo", "changeRemaining", "knowsDisguise", "checkpointRoleId" };

    /// <summary>Puts the cook's uniform on in front of a watcher, then starts taking it off (10 of 30 ticks done).</summary>
    private static World MidChange(ulong seed = 1)
    {
        var config = RoleWorlds.Config(RoleWorlds.Watcher("watcher", 2, 1, 0, 1));
        var (world, _) = TestWorlds.Create(config, seed);
        world.Tick();
        RoleWorlds.PutOn(world);
        world.Enqueue(new ChangeRoleCommand());
        world.Run(10);
        return world;
    }

    [Fact]
    public void WithoutRoles_TheSavedStateHasNoRoleKeys_SoOldStateHashesHold()
    {
        var world = World.CreateNew(TestWorlds.DefaultConfig, 3);
        world.Run(400);

        var json = WorldStateSerializer.Serialize(world.State);

        foreach (var key in RoleKeys) json.Should().NotContain($"\"{key}\"");
    }

    [Fact]
    public void AWornRole_AKnowerAndAChangeInProgress_RoundTripThroughJson()
    {
        var world = MidChange();
        world.State.Player.RoleId.Should().Be("cook");
        world.State.Player.ChangingTo.Should().Be("", "taking it off");

        var json = WorldStateSerializer.Serialize(world.State);
        var restored = WorldStateSerializer.Deserialize(json);

        WorldStateSerializer.Serialize(restored).Should().Be(json);
        restored.Player.RoleId.Should().Be("cook");
        restored.Player.ChangeRemaining.Should().Be(world.State.Player.ChangeRemaining);
        restored.Npcs.Single(n => n.Id == "watcher").KnowsDisguise.Should().BeTrue();
    }

    [Fact]
    public void ALoadedStateWithARole_ContinuesExactlyLikeTheOriginal()
    {
        var original = MidChange();
        var loaded = new World(original.Config, WorldStateSerializer.Deserialize(WorldStateSerializer.Serialize(original.State)),
            new SplitMix64Random(0), new EventBus(), objectives: TestWorlds.Objectives);

        foreach (var w in new[] { original, loaded })
        {
            w.Run(40);
            w.Enqueue(new HideCommand());
            w.Enqueue(new MoveToCommand(7, 5, false));
            w.Run(120);
        }

        loaded.State.Player.RoleId.Should().BeNull("the change finished in both");
        WorldStateSerializer.Serialize(loaded.State).Should().Be(WorldStateSerializer.Serialize(original.State));
    }

    [Fact]
    public void SameSeedAndCommands_WithRoles_GiveTheSameState()
    {
        var a = MidChange(seed: 5);
        var b = MidChange(seed: 5);
        a.Run(200);
        b.Run(200);

        WorldStateSerializer.Serialize(a.State).Should().Be(WorldStateSerializer.Serialize(b.State));
    }

    [Fact]
    public void ChangeRoleCommand_HasAStableRecordingName()
    {
        var options = WdidJson.CreateOptions();
        var json = JsonSerializer.Serialize<ICommand>(new ChangeRoleCommand(), options);

        json.Should().Be("""{"type":"changeRole"}""");
        JsonSerializer.Deserialize<ICommand>(json, options).Should().BeOfType<ChangeRoleCommand>();
    }

    [Fact]
    public void ACollapse_PutsBackTheRoleWornWhenTheStepBegan_AndStopsAChange()
    {
        var (world, _) = RoleWorlds.Create(RoleWorlds.Config());
        world.State.Mission.CheckpointRoleId.Should().BeNull("the step began in the player's own clothes");
        RoleWorlds.PutOn(world);
        world.Enqueue(new ChangeRoleCommand());
        world.Run(5);

        DreamCollapse.Apply(world.Context);
        world.State.Player.RoleId.Should().BeNull();
        world.State.Player.IsChanging.Should().BeFalse();

        world.State.Mission.CheckpointRoleId = "cook"; // as if the step had begun in uniform
        DreamCollapse.Apply(world.Context);
        world.State.Player.RoleId.Should().Be("cook");
    }

    [Fact]
    public void ANewStep_RemembersTheRoleWorn()
    {
        var config = TestWorlds.DefaultConfig;
        var (world, events) = TestWorlds.Create(config, 2);
        world.Tick();
        world.State.Player.RoleId = "waiter";

        // Finish the first step (order at the counter) the quick way: the objective completes on interacting with it.
        world.State.Player.Position = new Geometry.GridPos(9, 9).Center;
        world.Enqueue(new InteractCommand());
        world.Run(3);

        events.OfType<MissionStepCompleted>().Should().NotBeEmpty();
        world.State.Mission.CheckpointRoleId.Should().Be("waiter");
    }
}
