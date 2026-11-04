using Wdid.Core.Geometry;

namespace Wdid.Core.Map;

/// <summary>
/// Builds the visibility polygon of a vision cone with the same rules as <see cref="LineOfSight.CanSee"/>, so the
/// presentation can draw exactly the area an NPC perceives. Rays are cast with <see cref="LineOfSight.CastRay"/> at every
/// critical angle (cone edges, each nearby occluder corner ±ε, where occluder edges cross the range circle) plus fine arc
/// samples; between two adjacent critical angles the boundary is a single straight wall edge, so the fan is exact
/// apart from the arc being drawn as short chords. Reuses its buffers: no allocations per call after warm-up.
/// </summary>
public sealed class VisionConeBuilder
{
    /// <summary>Angular spacing of arc samples (visual smoothness of the range circle only).</summary>
    public const float ArcStepDegrees = 2f;
    private const float CornerNudge = 1e-4f;

    private readonly WorldMap _map;
    private readonly LineOfSight _sight;
    private readonly bool[] _occluderEdge;
    private readonly List<float> _angles = new();

    public VisionConeBuilder(WorldMap map, LineOfSight sight)
    {
        _map = map;
        _sight = sight;
        _occluderEdge = new bool[map.Width * map.Height];
        for (var y = 0; y < map.Height; y++)
        for (var x = 0; x < map.Width; x++)
        {
            var p = new GridPos(x, y);
            _occluderEdge[(y * map.Width) + x] = map.IsOpaque(p) &&
                (!map.IsOpaque(new GridPos(x + 1, y)) || !map.IsOpaque(new GridPos(x - 1, y)) ||
                 !map.IsOpaque(new GridPos(x, y + 1)) || !map.IsOpaque(new GridPos(x, y - 1)));
        }
    }

    /// <summary>
    /// Fills <paramref name="rim"/> with the cone's boundary points in angular order (the fan centre is <paramref name="eye"/>).
    /// Leaves it empty if <paramref name="facing"/> is zero.
    /// </summary>
    public void Build(Vec2 eye, Vec2 facing, float range, float halfAngleDegrees, List<Vec2> rim)
    {
        rim.Clear();
        _angles.Clear();
        if (facing.IsZero || range <= 0) return;
        var baseAngle = facing.Angle;
        var half = halfAngleDegrees * MathF.PI / 180f;

        var arcStep = ArcStepDegrees * MathF.PI / 180f;
        var arcSamples = Math.Max(1, (int)MathF.Ceiling(2 * half / arcStep));
        for (var i = 0; i <= arcSamples; i++) _angles.Add(-half + (2 * half * i / arcSamples));

        var reach = (int)MathF.Ceiling(range) + 1;
        var eyeTile = GridPos.FromWorld(eye);
        for (var y = eyeTile.Y - reach; y <= eyeTile.Y + reach; y++)
        for (var x = eyeTile.X - reach; x <= eyeTile.X + reach; x++)
        {
            if (x < 0 || y < 0 || x >= _map.Width || y >= _map.Height || !_occluderEdge[(y * _map.Width) + x]) continue;
            AddCorner(eye, new Vec2(x, y), baseAngle, half, range);
            AddCorner(eye, new Vec2(x + 1, y), baseAngle, half, range);
            AddCorner(eye, new Vec2(x, y + 1), baseAngle, half, range);
            AddCorner(eye, new Vec2(x + 1, y + 1), baseAngle, half, range);
            AddEdgeCrossings(eye, x, y, baseAngle, half, range);
        }

        _angles.Sort();
        var last = float.NegativeInfinity;
        foreach (var delta in _angles)
        {
            if (delta - last < 1e-6f) continue;
            last = delta;
            var dir = Vec2.FromAngle(baseAngle + delta);
            rim.Add(eye + (dir * _sight.CastRay(eye, dir, range)));
        }
    }

    private void AddCorner(Vec2 eye, Vec2 corner, float baseAngle, float half, float range)
    {
        if (Vec2.Distance(eye, corner) > range + 1e-3f) return;
        AddAngle((corner - eye).Angle, baseAngle, half, nudge: true);
    }

    /// <summary>Where the four edges of tile (x, y) cross the range circle: the boundary switches between wall and arc there.</summary>
    private void AddEdgeCrossings(Vec2 eye, int x, int y, float baseAngle, float half, float range)
    {
        var r2 = range * range;
        for (var side = 0; side < 2; side++)
        {
            float vx = x + side, hy = y + side;
            var dxv = vx - eye.X;
            if (dxv * dxv <= r2)
            {
                var off = MathF.Sqrt(r2 - (dxv * dxv));
                for (var sign = -1; sign <= 1; sign += 2)
                {
                    var py = eye.Y + (sign * off);
                    if (py >= y && py <= y + 1) AddAngle(MathF.Atan2(py - eye.Y, dxv), baseAngle, half, nudge: true);
                }
            }

            var dyh = hy - eye.Y;
            if (dyh * dyh <= r2)
            {
                var off = MathF.Sqrt(r2 - (dyh * dyh));
                for (var sign = -1; sign <= 1; sign += 2)
                {
                    var px = eye.X + (sign * off);
                    if (px >= x && px <= x + 1) AddAngle(MathF.Atan2(dyh, px - eye.X), baseAngle, half, nudge: true);
                }
            }
        }
    }

    private void AddAngle(float absolute, float baseAngle, float half, bool nudge)
    {
        var delta = absolute - baseAngle;
        while (delta > MathF.PI) delta -= 2 * MathF.PI;
        while (delta < -MathF.PI) delta += 2 * MathF.PI;
        if (MathF.Abs(delta) > half) return;
        _angles.Add(delta);
        if (!nudge) return;
        if (delta - CornerNudge >= -half) _angles.Add(delta - CornerNudge);
        if (delta + CornerNudge <= half) _angles.Add(delta + CornerNudge);
    }
}
