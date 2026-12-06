namespace Plan2BIM.Sources.Dwg;

/// <summary>
/// The object coordinate system (OCS) of a DWG entity: arcs, circles, polylines, texts and block
/// references store their points in the plane of their normal, with axes chosen by AutoCAD's
/// arbitrary axis algorithm.
/// </summary>
/// <remarks>
/// For the normal +Z the OCS is the world; for −Z its X axis points along world −X, so a point
/// drawn from below is mirrored. A tilted entity keeps its points in its own plane.
/// </remarks>
public static class ObjectCoordinates
{
    /// <summary>Bound of the arbitrary axis algorithm: a normal this close to Z takes its X axis from world Y.</summary>
    private const double ArbitraryAxisBound = 1.0 / 64.0;

    /// <summary>A point in the coordinates of an entity with this normal, in world coordinates.</summary>
    /// <param name="normal">Normal of the entity; +Z when zero.</param>
    /// <param name="point">Point in the entity's coordinates.</param>
    public static (double X, double Y, double Z) ToWorld((double X, double Y, double Z) normal, (double X, double Y, double Z) point)
    {
        (double X, double Y, double Z) n = Normalize(normal);
        if (n == (0, 0, 0))
            return point;

        (double X, double Y, double Z) ax = Math.Abs(n.X) < ArbitraryAxisBound && Math.Abs(n.Y) < ArbitraryAxisBound
            ? Normalize(Cross((0, 1, 0), n))
            : Normalize(Cross((0, 0, 1), n));
        (double X, double Y, double Z) ay = Normalize(Cross(n, ax));
        return (
            point.X * ax.X + point.Y * ay.X + point.Z * n.X,
            point.X * ax.Y + point.Y * ay.Y + point.Z * n.Y,
            point.X * ax.Z + point.Y * ay.Z + point.Z * n.Z);
    }

    private static (double X, double Y, double Z) Cross((double X, double Y, double Z) u, (double X, double Y, double Z) v) =>
        (u.Y * v.Z - u.Z * v.Y, u.Z * v.X - u.X * v.Z, u.X * v.Y - u.Y * v.X);

    private static (double X, double Y, double Z) Normalize((double X, double Y, double Z) v)
    {
        double length = Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
        return length > 0 ? (v.X / length, v.Y / length, v.Z / length) : (0, 0, 0);
    }
}
