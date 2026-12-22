namespace Wdid.Core.Geometry;

/// <summary>
/// Integer tile coordinate. Tile (x, y) covers [x, x+1) × [y, y+1) in world units, so its centre is (x+0.5, y+0.5).
/// </summary>
public readonly record struct GridPos(int X, int Y)
{
    /// <summary>World-space centre of the tile.</summary>
    public Vec2 Center => new(X + 0.5f, Y + 0.5f);

    /// <summary>Tile containing a world position.</summary>
    public static GridPos FromWorld(Vec2 p) => new((int)MathF.Floor(p.X), (int)MathF.Floor(p.Y));

    /// <summary>Chebyshev (king-move) distance.</summary>
    public static int ChebyshevDistance(GridPos a, GridPos b) => Math.Max(Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));

    public static GridPos operator +(GridPos a, GridPos b) => new(a.X + b.X, a.Y + b.Y);

    /// <inheritdoc />
    public override string ToString() => $"[{X},{Y}]";
}
