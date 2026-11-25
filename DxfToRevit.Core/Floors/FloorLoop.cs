using DxfToRevit.Core.Geometry;
using netDxf;

namespace DxfToRevit.Core.Floors;

/// <summary>
/// A closed floor outline in millimetres: vertices with the DXF bulge of the segment that starts
/// at each vertex (0 for a straight segment), so arcs stay arcs when the floor is created.
/// </summary>
/// <remarks>
/// A bulge is the tangent of a quarter of the included angle of the arc: positive for a
/// counter-clockwise arc, 1 for a half circle. The closing vertex is not repeated; the last
/// segment runs from the last vertex back to the first.
/// </remarks>
public sealed class FloorLoop
{
    /// <summary>Largest angle (radians) of one segment when an arc is approximated.</summary>
    public const double MaxArcStepRadians = Math.PI / 18.0;

    /// <summary>Creates a loop.</summary>
    /// <param name="vertices">Vertices (at least three, or two when the loop has arcs).</param>
    /// <param name="bulges">Bulge per vertex; all straight when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="vertices"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The counts differ, or the loop has too few vertices or no area.</exception>
    public FloorLoop(IReadOnlyList<Vector2> vertices, IReadOnlyList<double>? bulges = null)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        var bulgeList = bulges?.ToList() ?? Enumerable.Repeat(0.0, vertices.Count).ToList();
        if (bulgeList.Count != vertices.Count)
            throw new ArgumentException("Every vertex needs a bulge.", nameof(bulges));

        bool hasArcs = bulgeList.Any(b => Math.Abs(b) > 1e-12);
        if (vertices.Count < (hasArcs ? 2 : 3))
            throw new ArgumentException("A floor loop needs at least three vertices, or two with arcs.", nameof(vertices));

        Vertices = vertices.ToList().AsReadOnly();
        Bulges = bulgeList.AsReadOnly();
        HasArcs = hasArcs;
        Points = Tessellate(Vertices, Bulges).AsReadOnly();
        Area = PolygonMetrics2D.AbsoluteArea(Points);
        if (Area <= 0)
            throw new ArgumentException("A floor loop must enclose an area.", nameof(vertices));

        PolygonMetrics2D.TryGetAreaCentroid(Points, out Vector2 centroid);
        Centroid = centroid;
    }

    /// <summary>Vertices in millimetres.</summary>
    public IReadOnlyList<Vector2> Vertices { get; }

    /// <summary>Bulge of the segment starting at each vertex.</summary>
    public IReadOnlyList<double> Bulges { get; }

    /// <summary>Whether any segment is an arc.</summary>
    public bool HasArcs { get; }

    /// <summary>The outline with arcs approximated by short segments, for geometric checks.</summary>
    public IReadOnlyList<Vector2> Points { get; }

    /// <summary>Enclosed area in mm² (from <see cref="Points"/>).</summary>
    public double Area { get; }

    /// <summary>Area-weighted centroid of <see cref="Points"/>.</summary>
    public Vector2 Centroid { get; }

    /// <summary>Creates the loop of a circle: two half-circle arcs.</summary>
    /// <param name="center">Centre in millimetres.</param>
    /// <param name="radiusMm">Radius in millimetres.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="radiusMm"/> is not positive.</exception>
    public static FloorLoop FromCircle(Vector2 center, double radiusMm)
    {
        if (radiusMm <= 0)
            throw new ArgumentOutOfRangeException(nameof(radiusMm));

        return new FloorLoop(
            new[] { new Vector2(center.X + radiusMm, center.Y), new Vector2(center.X - radiusMm, center.Y) },
            new[] { 1.0, 1.0 });
    }

    /// <summary>Whether the point is inside the loop or within <paramref name="toleranceMm"/> of its outline.</summary>
    /// <param name="point">Point in millimetres.</param>
    /// <param name="toleranceMm">Distance from the outline that still counts as inside.</param>
    public bool Contains(Vector2 point, double toleranceMm = 0) =>
        PolygonMetrics2D.ContainsPoint(Points, point, toleranceMm);

    /// <summary>Whether the point is inside the loop and farther than <paramref name="toleranceMm"/> from its outline.</summary>
    /// <param name="point">Point in millimetres.</param>
    /// <param name="toleranceMm">Distance from the outline that counts as on it.</param>
    public bool ContainsStrictly(Vector2 point, double toleranceMm) =>
        PolygonMetrics2D.ContainsPoint(Points, point) && DistanceToOutline(point) > toleranceMm;

    /// <summary>Shortest distance from the point to the outline.</summary>
    /// <param name="point">Point in millimetres.</param>
    public double DistanceToOutline(Vector2 point)
    {
        double best = double.MaxValue;
        for (int i = 0; i < Points.Count; i++)
            best = Math.Min(best, PolygonMetrics2D.DistanceToSegment(point, Points[i], Points[(i + 1) % Points.Count]));
        return best;
    }

    /// <summary>Whether every point of <paramref name="other"/> is inside this loop (within the tolerance) and it is smaller.</summary>
    /// <param name="other">Loop to test.</param>
    /// <param name="toleranceMm">Distance from the outline that still counts as inside.</param>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is <c>null</c>.</exception>
    public bool Encloses(FloorLoop other, double toleranceMm = 0)
    {
        ArgumentNullException.ThrowIfNull(other);
        return other.Area < Area && other.Points.All(p => Contains(p, toleranceMm));
    }

    /// <summary>Approximates the arcs by segments.</summary>
    private static List<Vector2> Tessellate(IReadOnlyList<Vector2> vertices, IReadOnlyList<double> bulges)
    {
        var points = new List<Vector2>();
        int n = vertices.Count;
        for (int i = 0; i < n; i++)
        {
            Vector2 start = vertices[i];
            Vector2 end = vertices[(i + 1) % n];
            points.Add(start);

            double bulge = bulges[i];
            double chord = Vector2.Distance(start, end);
            if (Math.Abs(bulge) < 1e-12 || chord < 1e-9)
                continue;

            // The centre lies to the left of the chord for a counter-clockwise arc of up to 180°.
            double angle = 4.0 * Math.Atan(bulge);
            Vector2 direction = (end - start) / chord;
            var left = new Vector2(-direction.Y, direction.X);
            Vector2 middle = (start + end) / 2.0;
            Vector2 center = middle + left * (chord / 2.0 / Math.Tan(angle / 2.0));
            double radius = Vector2.Distance(center, start);
            double startAngle = Math.Atan2(start.Y - center.Y, start.X - center.X);

            int steps = Math.Max(2, (int)Math.Ceiling(Math.Abs(angle) / MaxArcStepRadians));
            for (int k = 1; k < steps; k++)
            {
                double a = startAngle + angle * k / steps;
                points.Add(new Vector2(center.X + radius * Math.Cos(a), center.Y + radius * Math.Sin(a)));
            }
        }

        return points;
    }
}
