using Wdid.Core.Geometry;

namespace Wdid.Core.Map;

/// <summary>
/// Grid raycasting (Amanatides–Woo DDA) over opaque tiles, plus vision-cone tests.
/// Lives in Core so "who can see what" is deterministic and unit-testable.
/// </summary>
public sealed class LineOfSight
{
    private const float CornerEpsilon = 1e-5f;
    private readonly WorldMap _map;

    public LineOfSight(WorldMap map) => _map = map;

    /// <summary>
    /// True if no opaque tile lies on the segment from <paramref name="from"/> to <paramref name="to"/>.
    /// The observer's own tile is ignored; the target tile counts. A ray passing exactly through a tile corner is
    /// blocked if either tile beside the corner is opaque (no peeking through diagonal wall gaps).
    /// </summary>
    public bool IsClear(Vec2 from, Vec2 to)
    {
        var cell = GridPos.FromWorld(from);
        var end = GridPos.FromWorld(to);
        if (cell == end) return true;

        var dx = to.X - from.X;
        var dy = to.Y - from.Y;
        var stepX = Math.Sign(dx);
        var stepY = Math.Sign(dy);
        var tDeltaX = dx != 0 ? MathF.Abs(1f / dx) : float.PositiveInfinity;
        var tDeltaY = dy != 0 ? MathF.Abs(1f / dy) : float.PositiveInfinity;
        var tMaxX = dx > 0 ? (cell.X + 1 - from.X) / dx : dx < 0 ? (from.X - cell.X) / -dx : float.PositiveInfinity;
        var tMaxY = dy > 0 ? (cell.Y + 1 - from.Y) / dy : dy < 0 ? (from.Y - cell.Y) / -dy : float.PositiveInfinity;

        var guard = Math.Abs(end.X - cell.X) + Math.Abs(end.Y - cell.Y) + 2;
        for (var i = 0; i < guard && cell != end; i++)
        {
            if (MathF.Abs(tMaxX - tMaxY) < CornerEpsilon)
            {
                if (_map.IsOpaque(new GridPos(cell.X + stepX, cell.Y)) || _map.IsOpaque(new GridPos(cell.X, cell.Y + stepY)))
                    return false;
                cell = new GridPos(cell.X + stepX, cell.Y + stepY);
                tMaxX += tDeltaX;
                tMaxY += tDeltaY;
            }
            else if (tMaxX < tMaxY)
            {
                cell = new GridPos(cell.X + stepX, cell.Y);
                tMaxX += tDeltaX;
            }
            else
            {
                cell = new GridPos(cell.X, cell.Y + stepY);
                tMaxY += tDeltaY;
            }

            if (_map.IsOpaque(cell)) return false;
        }

        return true;
    }

    /// <summary>
    /// Vision-cone test: target within <paramref name="range"/>, within <paramref name="halfAngleDegrees"/> of
    /// <paramref name="facing"/>, and with a clear line of sight.
    /// </summary>
    public bool CanSee(Vec2 eye, Vec2 facing, Vec2 target, float range, float halfAngleDegrees)
    {
        var toTarget = target - eye;
        var distance = toTarget.Length;
        if (distance > range) return false;
        if (distance > 1e-4f)
        {
            var dir = facing.Normalized();
            if (dir.IsZero) return false;
            var cos = Vec2.Dot(dir, toTarget / distance);
            if (cos < MathF.Cos(halfAngleDegrees * MathF.PI / 180f) - 1e-6f) return false;
        }

        return IsClear(eye, target);
    }
}
