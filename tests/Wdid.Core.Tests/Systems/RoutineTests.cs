using Wdid.Core.Geometry;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Systems;

public sealed class RoutineTests
{
    private static readonly string[] Rows =
    {
        "#########",
        "#.......#",
        "#.#####.#",
        "#.#kkk#.#",
        "#.#k#k#.#",
        "#...k...#",
        "#########",
    };

    [Fact]
    public void Npc_WalksToNextStop_ThenWaits()
    {
        var npc = TestWorlds.Npc("n", 1, 1, wait: 2, extraStops: (7, 1));
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(Rows, 1, 5, npcs: new[] { npc }));

        world.Run(40); // 2 s waiting at the first stop
        GridPos.FromWorld(world.State.Npcs[0].Position).Should().Be(new GridPos(1, 1));

        world.Run(100); // 6 tiles at 2 tiles/s
        var state = world.State.Npcs[0];
        GridPos.FromWorld(state.Position).Should().Be(new GridPos(7, 1));
        state.Waiting.Should().BeTrue();
    }

    [Fact]
    public void Customers_GoAroundRestrictedZones_StaffWalkThrough()
    {
        // From (3,5)... the kitchen column (4,5) is restricted; (4,4)/(4,3) kitchen; going from (3,5) to (5,5).
        var customer = TestWorlds.Npc("customer", 3, 5, wait: 0.05f, extraStops: (5, 5));
        var staff = TestWorlds.Npc("staff", 3, 5, staff: true, wait: 0.05f, extraStops: (5, 5));
        var (world, _) = TestWorlds.Create(TestWorlds.Custom(Rows, 1, 1, npcs: new[] { customer, staff }));

        world.Run(3);

        var customerPath = world.State.Npcs[0].Path;
        var staffPath = world.State.Npcs[1].Path;
        customerPath.Should().NotContain(p => world.Map.TileAt(p).ZoneId == "kitchen");
        staffPath.Should().Contain(p => world.Map.TileAt(p).ZoneId == "kitchen");
        customerPath.Count.Should().BeGreaterThan(staffPath.Count);
    }
}
