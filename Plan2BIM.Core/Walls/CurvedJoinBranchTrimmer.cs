using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Walls;

/// <summary>
/// Pulls back a wall that runs into a straight wall right where that wall turns into a curved one.
/// </summary>
/// <remarks>
/// A wall meeting another one in a T is extended to the other wall's centre line. When the other
/// wall ends there (closer than half the branch's thickness) and a curved wall goes on from that
/// end, the branch's end lies inside the join of the straight and the curved wall, and Revit
/// reports the walls as overlapping. Such a branch ends at the face of the wall it meets instead.
/// </remarks>
public static class CurvedJoinBranchTrimmer
{
    /// <summary>Trims the branches that end in the join of a straight and a curved wall.</summary>
    /// <param name="centerLines">Straight wall centre lines.</param>
    /// <param name="thicknessMm">Thickness of each centre line (same order and count).</param>
    /// <param name="curvedEnds">Ends of the curved walls.</param>
    /// <returns>The centre lines, in the same order and count.</returns>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The two lists have different lengths.</exception>
    public static IReadOnlyList<LineSegment2D> Trim(
        IReadOnlyList<LineSegment2D> centerLines, IReadOnlyList<double> thicknessMm, IReadOnlyList<Vector2> curvedEnds) =>
        Trim(centerLines, thicknessMm, curvedEnds, out _);

    /// <summary>Trims the branches that end in the join of a straight and a curved wall, and tells where.</summary>
    /// <param name="centerLines">Straight wall centre lines.</param>
    /// <param name="thicknessMm">Thickness of each centre line (same order and count).</param>
    /// <param name="curvedEnds">Ends of the curved walls.</param>
    /// <param name="trimmedEnds">The new ends of the trimmed branches: walls must not be joined there.</param>
    /// <returns>The centre lines, in the same order and count.</returns>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">The two lists have different lengths.</exception>
    public static IReadOnlyList<LineSegment2D> Trim(
        IReadOnlyList<LineSegment2D> centerLines, IReadOnlyList<double> thicknessMm, IReadOnlyList<Vector2> curvedEnds,
        out IReadOnlyList<Vector2> trimmedEnds)
    {
        var newEnds = new List<Vector2>();
        trimmedEnds = newEnds;
        ArgumentNullException.ThrowIfNull(centerLines);
        ArgumentNullException.ThrowIfNull(thicknessMm);
        ArgumentNullException.ThrowIfNull(curvedEnds);
        if (centerLines.Count != thicknessMm.Count)
            throw new ArgumentException("centerLines and thicknessMm length mismatch.");

        const double tolerance = GeometryTolerance.PointDistanceMm;
        var result = centerLines.ToList();
        if (curvedEnds.Count == 0)
            return result;

        for (int b = 0; b < result.Count; b++)
        {
            for (int m = 0; m < centerLines.Count; m++)
            {
                if (m == b || centerLines[m].IsDegenerate || result[b].IsDegenerate)
                    continue;

                LineSegment2D main = centerLines[m];
                Vector2 mainDirection = Vector2.Normalize(main.Direction);
                foreach (bool atEnd in new[] { false, true })
                {
                    LineSegment2D branch = result[b];
                    Vector2 point = atEnd ? branch.End : branch.Start;
                    Vector2 other = atEnd ? branch.Start : branch.End;

                    // The branch end on the main centre line, beside an end of the main wall where a curved wall goes on.
                    if (DistanceToLine(point, main.Start, mainDirection) > tolerance)
                        continue;
                    Vector2? joint = new[] { main.Start, main.End }
                        .Where(e => curvedEnds.Any(c => Vector2.Distance(c, e) <= tolerance))
                        .Cast<Vector2?>()
                        .FirstOrDefault(e => Vector2.Distance(e!.Value, point) is var d && d > tolerance && d <= thicknessMm[b] / 2 + tolerance);
                    if (joint is null)
                        continue;

                    // Back along the branch to the face of the main wall.
                    Vector2 back = Vector2.Normalize(other - point);
                    double sine = Math.Abs(Vector2.CrossProduct(back, mainDirection));
                    if (sine < 0.1)
                        continue;
                    double pull = thicknessMm[m] / 2 / sine;
                    if (pull >= branch.Length - tolerance)
                        continue;

                    Vector2 trimmed = point + back * pull;
                    newEnds.Add(trimmed);
                    result[b] = atEnd ? new LineSegment2D(branch.Start, trimmed) : new LineSegment2D(trimmed, branch.End);
                }
            }
        }

        return result;
    }

    private static double DistanceToLine(Vector2 point, Vector2 origin, Vector2 unitDirection) =>
        Math.Abs(Vector2.CrossProduct(unitDirection, point - origin));
}
