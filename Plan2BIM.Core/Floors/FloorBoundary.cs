using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// The outline of one floor: an outer loop and the loops cut out of it (shafts, stairs).
/// </summary>
public sealed class FloorBoundary
{
    /// <summary>Creates a boundary.</summary>
    /// <param name="outer">Outer loop.</param>
    /// <param name="holes">Loops inside <paramref name="outer"/>; none when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="outer"/> is <c>null</c>.</exception>
    public FloorBoundary(FloorLoop outer, IReadOnlyList<FloorLoop>? holes = null)
    {
        Outer = outer ?? throw new ArgumentNullException(nameof(outer));
        Holes = (holes ?? Array.Empty<FloorLoop>()).ToList().AsReadOnly();
    }

    /// <summary>Outer loop.</summary>
    public FloorLoop Outer { get; }

    /// <summary>Loops cut out of the floor.</summary>
    public IReadOnlyList<FloorLoop> Holes { get; }

    /// <summary>Net area in mm²: the outer loop less the holes.</summary>
    public double Area => Outer.Area - Holes.Sum(h => h.Area);

    /// <summary>
    /// Whether the point lies on the floor: inside the outer loop (within the tolerance) and not
    /// farther than the tolerance inside a hole.
    /// </summary>
    /// <param name="point">Point in millimetres.</param>
    /// <param name="toleranceMm">Distance from an outline that still counts as on the floor.</param>
    public bool Contains(Vector2 point, double toleranceMm = 0) =>
        Outer.Contains(point, toleranceMm) && !Holes.Any(h => h.ContainsStrictly(point, toleranceMm));

    /// <summary>
    /// Whether the point lies on the floor and farther than the tolerance from every outline.
    /// </summary>
    /// <param name="point">Point in millimetres.</param>
    /// <param name="toleranceMm">Distance from an outline that counts as on it.</param>
    public bool ContainsStrictly(Vector2 point, double toleranceMm) =>
        Outer.ContainsStrictly(point, toleranceMm) && !Holes.Any(h => h.Contains(point, toleranceMm));
}
