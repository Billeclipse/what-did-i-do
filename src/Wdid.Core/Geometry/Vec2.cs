namespace Wdid.Core.Geometry;

/// <summary>
/// Minimal float 2D vector owned by Core so the simulation never depends on an engine vector type
/// and serializes as plain {"x":..,"y":..} JSON.
/// </summary>
public readonly record struct Vec2(float X, float Y)
{
    /// <summary>(0,0).</summary>
    public static Vec2 Zero => new(0, 0);

    /// <summary>Euclidean length.</summary>
    public float Length => MathF.Sqrt((X * X) + (Y * Y));

    /// <summary>Squared length (cheap comparisons).</summary>
    public float LengthSquared => (X * X) + (Y * Y);

    /// <summary>True when both components are zero.</summary>
    public bool IsZero => X == 0 && Y == 0;

    /// <summary>Unit vector in the same direction, or zero.</summary>
    public Vec2 Normalized()
    {
        var len = Length;
        return len < 1e-6f ? Zero : new Vec2(X / len, Y / len);
    }

    /// <summary>Distance between two points.</summary>
    public static float Distance(Vec2 a, Vec2 b) => (a - b).Length;

    /// <summary>Dot product.</summary>
    public static float Dot(Vec2 a, Vec2 b) => (a.X * b.X) + (a.Y * b.Y);

    /// <summary>Linear interpolation.</summary>
    public static Vec2 Lerp(Vec2 a, Vec2 b, float t) => a + ((b - a) * t);

    /// <summary>Unit vector for an angle in radians (0 = +X, grows towards +Y).</summary>
    public static Vec2 FromAngle(float radians) => new(MathF.Cos(radians), MathF.Sin(radians));

    /// <summary>Angle of this vector in radians.</summary>
    public float Angle => MathF.Atan2(Y, X);

    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);
    public static Vec2 operator -(Vec2 a) => new(-a.X, -a.Y);
    public static Vec2 operator *(Vec2 a, float s) => new(a.X * s, a.Y * s);
    public static Vec2 operator /(Vec2 a, float s) => new(a.X / s, a.Y / s);

    /// <inheritdoc />
    public override string ToString() => FormattableString.Invariant($"({X:0.##}, {Y:0.##})");
}
