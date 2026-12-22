using Wdid.Core.Geometry;
using Wdid.Core.Map;

namespace Wdid.Core.Systems;

/// <summary>
/// Moves a circular body through the tile grid with axis-separated collision and small sub-steps,
/// so fast movement never tunnels through walls.
/// </summary>
public sealed class BodyMover
{
    private const float MaxSubStep = 0.1f;
    private readonly WorldMap _map;

    public BodyMover(WorldMap map) => _map = map;

    /// <summary>True if a circle at <paramref name="p"/> overlaps any tile for which <paramref name="blocked"/> is true.</summary>
    public bool Overlaps(Vec2 p, float radius, Func<TileInfo, bool> blocked)
    {
        var minX = (int)MathF.Floor(p.X - radius);
        var maxX = (int)MathF.Floor(p.X + radius);
        var minY = (int)MathF.Floor(p.Y - radius);
        var maxY = (int)MathF.Floor(p.Y + radius);
        for (var y = minY; y <= maxY; y++)
        for (var x = minX; x <= maxX; x++)
        {
            if (!blocked(_map.TileAt(new GridPos(x, y)))) continue;
            var cx = Math.Clamp(p.X, x, x + 1);
            var cy = Math.Clamp(p.Y, y, y + 1);
            var dx = p.X - cx;
            var dy = p.Y - cy;
            if ((dx * dx) + (dy * dy) < radius * radius - 1e-6f) return true;
        }

        return false;
    }

    /// <summary>
    /// Moves by <paramref name="delta"/>, sliding along blocked tiles and (if given) refusing sub-steps that
    /// <paramref name="bodyBlocked"/>(from, to) rejects (other actors). Returns the new position.
    /// </summary>
    public Vec2 Move(Vec2 position, Vec2 delta, float radius, Func<TileInfo, bool> blocked, Func<Vec2, Vec2, bool>? bodyBlocked = null)
    {
        var length = delta.Length;
        if (length <= 0) return position;
        var steps = Math.Max(1, (int)MathF.Ceiling(length / MaxSubStep));
        var step = delta / steps;
        var p = position;
        for (var i = 0; i < steps; i++)
        {
            var nx = new Vec2(p.X + step.X, p.Y);
            if (!Overlaps(nx, radius, blocked) && bodyBlocked?.Invoke(p, nx) != true) p = nx;
            var ny = new Vec2(p.X, p.Y + step.Y);
            if (!Overlaps(ny, radius, blocked) && bodyBlocked?.Invoke(p, ny) != true) p = ny;
        }

        return p;
    }
}
