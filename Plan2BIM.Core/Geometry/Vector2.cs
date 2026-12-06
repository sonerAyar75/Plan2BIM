using System.Globalization;

namespace Plan2BIM.Core.Geometry;

/// <summary>
/// A point or direction in the plan (millimetres), Plan2BIM's own type so that the core does not
/// depend on the library a drawing is read with.
/// </summary>
/// <remarks>
/// It behaves as the vector of the netDxf library the core used before, so results did not change:
/// equality and <see cref="IsZero"/> allow 1e-12 per component, and normalizing a zero vector
/// gives <see cref="Zero"/>.
/// </remarks>
public partial struct Vector2 : IEquatable<Vector2>
{
    /// <summary>Tolerance of equality and <see cref="IsZero"/>, per component.</summary>
    public const double Epsilon = 1e-12;

    /// <summary>Creates a vector.</summary>
    /// <param name="x">X component.</param>
    /// <param name="y">Y component.</param>
    public Vector2(double x, double y)
    {
        X = x;
        Y = y;
    }

    /// <summary>X component.</summary>
    public double X { get; set; }

    /// <summary>Y component.</summary>
    public double Y { get; set; }

    /// <summary>The zero vector.</summary>
    public static Vector2 Zero => new(0, 0);

    /// <summary>Length of the vector.</summary>
    public readonly double Modulus() => Math.Sqrt(X * X + Y * Y);

    /// <summary>Whether both components are zero within <see cref="Epsilon"/>.</summary>
    /// <param name="u">Vector.</param>
    public static bool IsZero(Vector2 u) => IsNearZero(u.X) && IsNearZero(u.Y);

    /// <summary>Distance between two points.</summary>
    /// <param name="u">First point.</param>
    /// <param name="v">Second point.</param>
    public static double Distance(Vector2 u, Vector2 v) => (u - v).Modulus();

    /// <summary>Dot product.</summary>
    /// <param name="u">First vector.</param>
    /// <param name="v">Second vector.</param>
    public static double DotProduct(Vector2 u, Vector2 v) => u.X * v.X + u.Y * v.Y;

    /// <summary>Z component of the cross product: positive when <paramref name="v"/> turns counter-clockwise from <paramref name="u"/>.</summary>
    /// <param name="u">First vector.</param>
    /// <param name="v">Second vector.</param>
    public static double CrossProduct(Vector2 u, Vector2 v) => u.X * v.Y - u.Y * v.X;

    /// <summary>The vector with length 1; <see cref="Zero"/> for a zero vector.</summary>
    /// <param name="u">Vector.</param>
    public static Vector2 Normalize(Vector2 u)
    {
        double length = u.Modulus();
        return IsNearZero(length) ? Zero : new Vector2(u.X / length, u.Y / length);
    }

    /// <summary>Midpoint of two points.</summary>
    /// <param name="u">First point.</param>
    /// <param name="v">Second point.</param>
    public static Vector2 MidPoint(Vector2 u, Vector2 v) => new((u.X + v.X) * 0.5, (u.Y + v.Y) * 0.5);

    /// <summary>Sum.</summary>
    public static Vector2 operator +(Vector2 u, Vector2 v) => new(u.X + v.X, u.Y + v.Y);

    /// <summary>Difference.</summary>
    public static Vector2 operator -(Vector2 u, Vector2 v) => new(u.X - v.X, u.Y - v.Y);

    /// <summary>Opposite vector.</summary>
    public static Vector2 operator -(Vector2 u) => new(-u.X, -u.Y);

    /// <summary>Scaled vector.</summary>
    public static Vector2 operator *(Vector2 u, double a) => new(u.X * a, u.Y * a);

    /// <summary>Scaled vector.</summary>
    public static Vector2 operator *(double a, Vector2 u) => new(u.X * a, u.Y * a);

    /// <summary>Divided vector.</summary>
    public static Vector2 operator /(Vector2 u, double a) => new(u.X / a, u.Y / a);

    /// <summary>Equal within <see cref="Epsilon"/> per component.</summary>
    public static bool operator ==(Vector2 u, Vector2 v) => u.Equals(v);

    /// <summary>Not equal within <see cref="Epsilon"/> per component.</summary>
    public static bool operator !=(Vector2 u, Vector2 v) => !u.Equals(v);

    /// <inheritdoc />
    public readonly bool Equals(Vector2 other) => IsNearZero(X - other.X) && IsNearZero(Y - other.Y);

    /// <inheritdoc />
    public override readonly bool Equals(object? obj) => obj is Vector2 other && Equals(other);

    /// <inheritdoc />
    public override readonly int GetHashCode() => X.GetHashCode() ^ Y.GetHashCode();

    /// <summary>The components, separated by the list separator of the current culture.</summary>
    public override readonly string ToString() =>
        string.Format(CultureInfo.CurrentCulture, "{0}{2} {1}", X, Y, CultureInfo.CurrentCulture.TextInfo.ListSeparator);

    private static bool IsNearZero(double value) => Math.Abs(value) <= Epsilon;
}
