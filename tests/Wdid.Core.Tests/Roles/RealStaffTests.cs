using Wdid.Core.Config;
using Wdid.Core.Geometry;
using Wdid.Core.Judging;
using Wdid.Core.Layers;
using Wdid.Core.Simulation;
using Wdid.Core.State;
using Wdid.Core.Systems;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Roles;

/// <summary>
/// The real staff of the worn role watch the new colleague closely (GDD-roles §4.5, acceptance criterion 5): they gain
/// ×1.5 / ×1.75 / ×2.0 (per layer) from whatever is still strange for the role, are fooled otherwise, and notice an
/// ignored duty whenever they can see the player.
/// </summary>
public sealed class RealStaffTests
{
    private static NpcState Npc(World world, string id) => world.State.Npcs.Single(n => n.Id == id);

    private static Anomaly Act(double score, double? plain = null, string? role = "cook", string action = "run") =>
        new(1, 1, "pace", action, score, 0, "test", "test", new Vec2(4.5f, 2.5f), "room") { PlainScore = plain ?? score, Role = role };

    /// <summary>Two identical NPCs that see the act equally well; "chef" really is a cook.</summary>
    private static World ChefAndGuest(float multiplier)
    {
        var config = RoleWorlds.WithDuties(RoleWorlds.Config(RoleWorlds.Watcher("chef", 6, 1, 0, 1, alertness: 0.5f),
            RoleWorlds.Watcher("guest", 7, 1, 0, 1, alertness: 0.5f)), staffMultiplier: multiplier, requesters: Array.Empty<string>(),
            realStaff: new[] { "chef" });
        var (world, _) = RoleWorlds.Create(config);
        foreach (var npc in world.State.Npcs) world.Context.Frame.SightOfPlayer[npc.Id] = 0.5f;
        return world;
    }

    [Theory]
    [InlineData(1, 1.5f)]
    [InlineData(2, 1.75f)]
    [InlineData(3, 2.0f)]
    public void RealStaff_GainTheLayersMultiplier_FromWhatIsStillStrange(int layer, float expected)
    {
        var multiplier = LayerComposer.Compose(TestWorlds.DefaultConfig, layer).Roles!.RealStaffGainMultiplier;
        multiplier.Should().Be(expected, "layers.json: 1.5 / 1.75 / 2.0");
        var world = ChefAndGuest(multiplier);

        SuspicionSystem.Perceive(world.Context, Act(score: 0.3));

        var guest = Npc(world, "guest").Suspicion;
        guest.Should().BeGreaterThan(0);
        Npc(world, "chef").Suspicion.Should().BeApproximately(guest * expected, 1e-6f);
    }

    [Fact]
    public void RealStaff_AreFooled_ByWhatTheRoleMakesNormal()
    {
        var world = ChefAndGuest(1.5f);

        SuspicionSystem.Perceive(world.Context, Act(score: 0, plain: 0.8, action: ActionTypes.EnterZone));

        Npc(world, "chef").Suspicion.Should().Be(0, "a cook walking into the kitchen is nothing to a cook");
    }

    [Fact]
    public void WithoutTheirRole_RealStaffAreLikeAnyoneElse()
    {
        var world = ChefAndGuest(1.5f);

        SuspicionSystem.Perceive(world.Context, Act(score: 0.3, role: null));

        Npc(world, "chef").Suspicion.Should().Be(Npc(world, "guest").Suspicion);
    }

    [Fact]
    public void ARealCookWhoSawTheChange_GainsBothMultipliers()
    {
        var world = ChefAndGuest(1.5f);
        Npc(world, "chef").KnowsDisguise = true;

        SuspicionSystem.Perceive(world.Context, Act(score: 0.3));

        Npc(world, "chef").Suspicion.Should().BeApproximately(Npc(world, "guest").Suspicion * 2f * 1.5f, 1e-6f);
    }

    [Fact]
    public void RealStaff_NoticeAnIgnoredDuty_WheneverTheyCanSeeThePlayer_WhicheverWayTheyFace()
    {
        // Both look away from the player at (4,2); a wall would hide them, nothing else does.
        var config = RoleWorlds.WithDuties(RoleWorlds.Config(RoleWorlds.Watcher("chef", 6, 2, 1, 0), RoleWorlds.Watcher("guest", 7, 2, 1, 0)),
            requesters: Array.Empty<string>(), realStaff: new[] { "chef" });
        var (world, _) = RoleWorlds.Create(config);
        var ignored = new Anomaly(1, 1, "duty", ActionTypes.IgnoreDuty, 0.4, 0, "t", "t", new Vec2(4.5f, 2.5f), "room")
        {
            Role = "cook", NoticedByStaff = true,
        };

        SuspicionSystem.PerceptionOf(world.Context, Npc(world, "chef"), ignored).Strength.Should().BeGreaterThan(0);
        SuspicionSystem.PerceptionOf(world.Context, Npc(world, "guest"), ignored).Strength.Should().Be(0, "only staff turn round for a colleague's lapse");
        SuspicionSystem.PerceptionOf(world.Context, Npc(world, "chef"), ignored with { Role = null }).Strength
            .Should().Be(0, "without the role it is not their colleague");
        world.State.Player.Hidden = true;
        SuspicionSystem.PerceptionOf(world.Context, Npc(world, "chef"), ignored).Strength.Should().Be(0, "nobody sees a hidden player");
    }

    [Fact]
    public void DefaultData_Layer1IsTheBase_DeeperLayersMoveTheUniforms_AndAddTheirWaiters()
    {
        var loaded = TestWorlds.DefaultConfig;
        LayerComposer.Compose(loaded, 1).Should().BeSameAs(loaded, "layer 1 is the base balance bit for bit");
        string[] Spots(int layer, string role) => LayerComposer.Compose(loaded, layer).Roles!.Roles.Single(r => r.Id == role).UniformSpots.ToArray();
        IReadOnlyList<string> Staff(int layer, string role) => LayerComposer.Compose(loaded, layer).Roles!.Roles.Single(r => r.Id == role).RealStaff;

        Spots(1, "waiter").Should().Equal("restroom");
        Spots(2, "waiter").Should().Equal("phone_booth");
        Spots(3, "waiter").Should().Equal("bush_center");
        Spots(1, "conductor").Should().Equal("phone_booth");
        Spots(2, "conductor").Should().Equal("platform_crowd");
        Spots(3, "conductor").Should().Equal("phone_booth");
        Staff(2, "waiter").Should().Contain("kitchen_door_watcher", "the waiter by the kitchen door (a reserve watcher in layer 2) is one");
        Staff(3, "conductor").Should().Contain("conductor");
        LayerComposer.Compose(loaded, 3).Roles!.Duty!.CooldownSeconds.Should().Be(10f);
        LayerComposer.Compose(loaded, 2).Roles!.Duty!.CooldownSeconds.Should().Be(15f);
        loaded.Roles!.Duty!.CooldownSeconds.Should().Be(20f);
    }
}
