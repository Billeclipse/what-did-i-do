using Wdid.Core.Geometry;
using Wdid.Core.Map;
using Wdid.Core.Tests.Support;

namespace Wdid.Core.Tests.Map;

public sealed class LineOfSightTests
{
    private static LineOfSight Sight(params string[] rows) =>
        new(new WorldMap(TestWorlds.Custom(rows, 1, 1).Level));

    private static readonly string[] Room =
    {
        "##########",
        "#........#",
        "#...#....#",
        "#........#",
        "##########",
    };

    [Fact]
    public void OpenFloor_IsClear() => Sight(Room).IsClear(new Vec2(5.5f, 1.5f), new Vec2(8.5f, 3.5f)).Should().BeTrue();

    [Fact]
    public void WallBetween_Blocks() => Sight(Room).IsClear(new Vec2(2.5f, 2.5f), new Vec2(7.5f, 2.5f)).Should().BeFalse();

    [Fact]
    public void SameTile_IsClear() => Sight(Room).IsClear(new Vec2(1.2f, 1.2f), new Vec2(1.8f, 1.9f)).Should().BeTrue();

    [Fact]
    public void TargetInsideOpaqueTile_IsNotVisible() =>
        Sight(Room).IsClear(new Vec2(2.5f, 2.5f), new Vec2(4.5f, 2.5f)).Should().BeFalse();

    [Fact]
    public void RayAlongWallEdge_IsClearWhenNotEnteringWall() =>
        Sight(Room).IsClear(new Vec2(1.5f, 1.5f), new Vec2(8.5f, 1.5f)).Should().BeTrue();

    [Fact]
    public void DiagonalGapBetweenTwoWallCorners_IsBlocked()
    {
        var sight = Sight(
            "######",
            "#..#.#",
            "#.#..#",
            "#....#",
            "######");

        // Through the exact corner shared by walls (3,1) and (2,2).
        sight.IsClear(new Vec2(2.5f, 1.5f), new Vec2(3.5f, 2.5f)).Should().BeFalse();
    }

    [Fact]
    public void ExactCornerWithOneOpaqueNeighbour_IsBlockedConservatively()
    {
        var sight = Sight(
            "#####",
            "#.#.#",
            "#...#",
            "#...#",
            "#####");

        // The diagonal passes exactly through the corner (2,2); wall (2,1) touches it.
        sight.IsClear(new Vec2(1.5f, 1.5f), new Vec2(3.5f, 3.5f)).Should().BeFalse();
    }

    [Fact]
    public void ExactCornerWithoutOpaqueNeighbours_IsClear() =>
        Sight(Room).IsClear(new Vec2(1.5f, 1.5f), new Vec2(3.5f, 3.5f)).Should().BeTrue();

    [Theory]
    [InlineData(0f, true)]
    [InlineData(59f, true)]
    [InlineData(61f, false)]
    [InlineData(180f, false)]
    public void VisionCone_RespectsHalfAngle(float angleDegrees, bool visible)
    {
        var sight = Sight(Room);
        var eye = new Vec2(5.5f, 3.5f);
        var facing = new Vec2(1, 0);
        var dir = Vec2.FromAngle(angleDegrees * MathF.PI / 180f);
        var target = eye + (new Vec2(dir.X, -MathF.Abs(dir.Y)) * 1.5f);

        sight.CanSee(eye, facing, target, 7, 60).Should().Be(visible);
    }

    [Fact]
    public void VisionCone_RespectsRangeAndWalls()
    {
        var sight = Sight(Room);

        sight.CanSee(new Vec2(1.5f, 1.5f), new Vec2(1, 0), new Vec2(8.5f, 1.5f), 7.0f, 60).Should().BeTrue();
        sight.CanSee(new Vec2(1.5f, 1.5f), new Vec2(1, 0), new Vec2(8.5f, 1.5f), 6.9f, 60).Should().BeFalse();
        sight.CanSee(new Vec2(2.5f, 2.5f), new Vec2(1, 0), new Vec2(6.5f, 2.5f), 7, 60).Should().BeFalse();
    }

    [Fact]
    public void VisionCone_ZeroFacingSeesNothingButOwnPosition()
    {
        var sight = Sight(Room);

        sight.CanSee(new Vec2(2.5f, 1.5f), Vec2.Zero, new Vec2(3.5f, 1.5f), 7, 60).Should().BeFalse();
        sight.CanSee(new Vec2(2.5f, 1.5f), Vec2.Zero, new Vec2(2.5f, 1.5f), 7, 60).Should().BeTrue();
    }
}
