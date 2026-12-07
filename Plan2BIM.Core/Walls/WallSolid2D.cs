using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Walls;

/// <summary>
/// 2D wall footprint: the closed rectangle obtained by offsetting a centre line by half the wall
/// thickness on each side. Used for the pre-Revit DXF simulation and as input for wall creation.
/// </summary>
public sealed class WallSolid2D
{
    /// <summary>Source centre line in millimetres.</summary>
    public LineSegment2D CenterLine { get; }

    /// <summary>Wall thickness in millimetres.</summary>
    public double ThicknessMm { get; }

    /// <summary>
    /// Closed polygon vertices; the first vertex is not repeated (write it with the closed flag set).
    /// Order: start-left, end-left, end-right, start-right.
    /// </summary>
    public IReadOnlyList<Vector2> Outline { get; }

    /// <summary>Creates a footprint.</summary>
    /// <param name="centerLine">Source centre line.</param>
    /// <param name="thicknessMm">Wall thickness in millimetres; must be positive.</param>
    /// <param name="outline">Footprint vertices (at least three).</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="thicknessMm"/> is not positive.</exception>
    /// <exception cref="ArgumentException">The outline has fewer than three vertices.</exception>
    public WallSolid2D(
        LineSegment2D centerLine,
        double thicknessMm,
        IReadOnlyList<Vector2> outline)
    {
        ArgumentNullException.ThrowIfNull(centerLine);
        ArgumentNullException.ThrowIfNull(outline);

        if (thicknessMm <= 0)
            throw new ArgumentOutOfRangeException(nameof(thicknessMm));

        if (outline.Count < 3)
            throw new ArgumentException("Outline must have at least 3 vertices.", nameof(outline));

        CenterLine = centerLine;
        ThicknessMm = thicknessMm;
        Outline = outline.ToList().AsReadOnly();
    }

    /// <summary>
    /// The centre line arc of a curved wall; <c>null</c> for a straight wall. A curved wall's
    /// <see cref="CenterLine"/> is the chord from the arc's start to its end.
    /// </summary>
    public Arc2D? CenterArc { get; private init; }

    /// <summary>
    /// Whether the start of the centre line must not be joined to other walls: it ends at the face of
    /// a wall right where that wall turns into a curved one (<see cref="CurvedJoinBranchTrimmer"/>).
    /// </summary>
    public bool UnjoinedStart { get; init; }

    /// <summary>Whether the end of the centre line must not be joined to other walls (see <see cref="UnjoinedStart"/>).</summary>
    public bool UnjoinedEnd { get; init; }

    /// <summary>Whether the wall is curved.</summary>
    public bool IsCurved => CenterArc is not null;

    /// <summary>A curved wall: its outline is the ring sector between its faces, as points.</summary>
    /// <param name="centerArc">The centre line arc.</param>
    /// <param name="thicknessMm">Wall thickness in millimetres.</param>
    /// <exception cref="ArgumentNullException"><paramref name="centerArc"/> is <c>null</c>.</exception>
    public static WallSolid2D FromArc(Arc2D centerArc, double thicknessMm)
    {
        ArgumentNullException.ThrowIfNull(centerArc);
        IReadOnlyList<Vector2> outer = centerArc.WithRadius(centerArc.Radius + thicknessMm / 2).Points();
        IReadOnlyList<Vector2> inner = centerArc.WithRadius(centerArc.Radius - thicknessMm / 2).Points();
        List<Vector2> outline = outer.Concat(inner.Reverse()).ToList();
        return new WallSolid2D(new LineSegment2D(centerArc.Start, centerArc.End), thicknessMm, outline) { CenterArc = centerArc };
    }
}
