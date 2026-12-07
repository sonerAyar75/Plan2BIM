using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Openings;
using Plan2BIM.Core.Walls;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Import;

/// <summary>
/// Finds the model element that an import request would duplicate, so that importing an updated
/// drawing again only creates what is new. Matching is geometric, on the same level:
/// <list type="bullet">
/// <item>a wall matches an existing wall of the same thickness whose location line covers the
/// requested centre line; a curved wall matches an existing curved wall with the same ends and
/// middle point;</item>
/// <item>a column matches an existing column at the same plan location;</item>
/// <item>a door, window or opening matches an element of the same category at the same location;</item>
/// <item>a floor matches an existing floor of the same kind with the same centroid and area.</item>
/// </list>
/// A wall that was lengthened or moved in the drawing does not match, so it is created again.
/// </summary>
public sealed class ExistingElementMatcher
{
    private readonly ExistingElements _existing;

    /// <summary>Creates the matcher.</summary>
    /// <param name="existing">Elements of the model.</param>
    /// <exception cref="ArgumentNullException"><paramref name="existing"/> is <c>null</c>.</exception>
    public ExistingElementMatcher(ExistingElements existing)
    {
        _existing = existing ?? throw new ArgumentNullException(nameof(existing));
    }

    /// <summary>Largest distance between a requested and an existing location (default 10 mm).</summary>
    public double ToleranceMm { get; init; } = 10.0;

    /// <summary>Largest thickness difference between a requested and an existing wall (default 1 mm).</summary>
    public double ThicknessToleranceMm { get; init; } = 1.0;

    /// <summary>The existing wall that covers the requested wall, if any.</summary>
    /// <param name="request">Wall request.</param>
    public string? FindWall(WallCreationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _existing.Walls.FirstOrDefault(w =>
                SameLevel(w.LevelName, request.Placement.LevelName) &&
                Math.Abs(w.ThicknessMm - request.Type.ThicknessMm) <= ThicknessToleranceMm &&
                (request.ArcMidMm is Vector2 mid ? SameArc(w, request.StartMm, request.EndMm, mid) : CoversLine(w, request)))
            ?.ElementId;
    }

    /// <summary>A straight wall whose location line covers both ends of the requested centre line.</summary>
    private bool CoversLine(ExistingWall wall, WallCreationRequest request) =>
        wall.ArcMidMm is null &&
        DistanceToSegment(request.StartMm, wall.StartMm, wall.EndMm) <= ToleranceMm &&
        DistanceToSegment(request.EndMm, wall.StartMm, wall.EndMm) <= ToleranceMm;

    /// <summary>A curved wall with the same ends (in either direction) and the same middle point.</summary>
    private bool SameArc(ExistingWall wall, Vector2 start, Vector2 end, Vector2 mid) =>
        wall.ArcMidMm is Vector2 wallMid &&
        Vector2.Distance(wallMid, mid) <= ToleranceMm &&
        ((Vector2.Distance(wall.StartMm, start) <= ToleranceMm && Vector2.Distance(wall.EndMm, end) <= ToleranceMm) ||
         (Vector2.Distance(wall.StartMm, end) <= ToleranceMm && Vector2.Distance(wall.EndMm, start) <= ToleranceMm));

    /// <summary>The existing column at the requested location, if any.</summary>
    /// <param name="request">Column request.</param>
    public string? FindColumn(ColumnCreationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _existing.Columns.FirstOrDefault(c =>
                SameLevel(c.LevelName, request.Placement.LevelName) &&
                Vector2.Distance(c.LocationMm, request.CentroidMm) <= ToleranceMm)
            ?.ElementId;
    }

    /// <summary>The existing door, window or opening of the same category at the requested location, if any.</summary>
    /// <param name="request">Opening request.</param>
    public string? FindOpening(OpeningCreationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        return _existing.Openings.FirstOrDefault(o =>
                o.Category == request.Category &&
                SameLevel(o.LevelName, request.Placement.LevelName) &&
                Vector2.Distance(o.LocationMm, request.LocationMm) <= ToleranceMm)
            ?.ElementId;
    }

    /// <summary>Largest relative area difference between a requested and an existing floor (default 2 %).</summary>
    public double AreaToleranceRatio { get; init; } = 0.02;

    /// <summary>
    /// The existing floor of the same kind (structural or not) on the same level whose outer outline
    /// has the same centroid and about the same area, if any.
    /// </summary>
    /// <param name="request">Floor request.</param>
    public string? FindFloor(FloorCreationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        FloorLoop outer = request.Boundary.Outer;
        return _existing.Floors.FirstOrDefault(f =>
                f.IsStructural == request.IsStructural &&
                SameLevel(f.LevelName, request.LevelName) &&
                Vector2.Distance(f.CentroidMm, outer.Centroid) <= ToleranceMm &&
                Math.Abs(f.AreaMm2 - outer.Area) <= AreaToleranceRatio * outer.Area)
            ?.ElementId;
    }

    /// <summary>Splits requests into new ones and ones already in the model.</summary>
    /// <typeparam name="T">Request type.</typeparam>
    /// <param name="requests">Requests.</param>
    /// <param name="id">Request id.</param>
    /// <param name="find">Existing element id for a request, or <c>null</c>.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public static ExistingSplit<T> Split<T>(IEnumerable<T> requests, Func<T, string> id, Func<T, string?> find)
    {
        ArgumentNullException.ThrowIfNull(requests);
        ArgumentNullException.ThrowIfNull(id);
        ArgumentNullException.ThrowIfNull(find);

        var fresh = new List<T>();
        var existing = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (T request in requests)
        {
            if (find(request) is string elementId)
                existing[id(request)] = elementId;
            else
                fresh.Add(request);
        }

        return new ExistingSplit<T>(fresh, existing);
    }

    private static bool SameLevel(string? a, string? b) =>
        string.Equals(a?.Trim(), b?.Trim(), StringComparison.OrdinalIgnoreCase);

    private static double DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        double lengthSquared = Vector2.DotProduct(ab, ab);
        if (lengthSquared < 1e-12)
            return Vector2.Distance(p, a);

        double t = Math.Clamp(Vector2.DotProduct(p - a, ab) / lengthSquared, 0.0, 1.0);
        return Vector2.Distance(p, a + ab * t);
    }
}
