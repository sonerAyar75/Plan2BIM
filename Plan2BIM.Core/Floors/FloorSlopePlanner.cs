using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// Finds the sloped areas (showers) drawn on the slope layer (<c>FLOOR-SLOPE</c>): a closed outline
/// is the area, a closed outline or a circle inside it the drain, and lines from the area's
/// corners to the drain its creases.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>The drain's level is its level mark (<c>-0.01</c>); the edges' is the level mark in the area
/// outside the drain, or the room's without one.</description></item>
/// <item><description>Creases are drawn lines from an edge corner to a drain point (within <see cref="SnapMm"/>); without
/// any, each corner of the area falls to the nearest drain point.</description></item>
/// <item><description>The area becomes a floor of its own, its finish from the label in it or the room's, its screed
/// thinning towards the drain (see <see cref="FloorImportModule"/>).</description></item>
/// </list>
/// </remarks>
public static class FloorSlopePlanner
{
    /// <summary>Distance (mm) within which a crease end counts as on a corner or a drain point.</summary>
    public const double SnapMm = 5.0;

    /// <summary>Finds the sloped areas.</summary>
    /// <param name="outlines">Closed outlines on the slope layers.</param>
    /// <param name="lines">Lines on the slope layers.</param>
    /// <param name="labels">Labels on finish layers.</param>
    /// <param name="marks">Level marks.</param>
    /// <param name="datumMm">Finished floor of the storey; <c>null</c> without marks.</param>
    /// <param name="issues">Issues to add to.</param>
    /// <param name="toleranceMm">Distance within which a point on an outline counts as inside.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public static IReadOnlyList<FloorSlopePlan> Plan(
        IReadOnlyList<FloorSlopeOutline> outlines,
        IReadOnlyList<FloorSlopeLine> lines,
        IReadOnlyList<RoomFinishLabel> labels,
        IReadOnlyList<LevelMark> marks,
        double? datumMm,
        ICollection<FloorIssue> issues,
        double toleranceMm = 1.0)
    {
        ArgumentNullException.ThrowIfNull(outlines);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(marks);
        ArgumentNullException.ThrowIfNull(issues);

        var plans = new List<FloorSlopePlan>();
        List<FloorSlopeOutline> areas = outlines
            .Where(o => !outlines.Any(other => !ReferenceEquals(other, o) && other.Loop.Encloses(o.Loop, toleranceMm)))
            .ToList();
        foreach (FloorSlopeOutline area in areas)
        {
            Vector2 at = area.Loop.Centroid;
            List<FloorSlopeOutline> drains = outlines
                .Where(o => !ReferenceEquals(o, area) && area.Loop.Encloses(o.Loop, toleranceMm))
                .OrderByDescending(o => o.Loop.Area)
                .ToList();
            if (drains.Count == 0)
            {
                issues.Add(FloorIssue.Warning(FloorIssueCode.SlopeWithoutDrain, area.Handle, at,
                    $"Sloped area {area.Handle} ({area.SourceLayer}) has no drain: draw its outline, or a circle for a point drain, inside it. It stays flat."));
                continue;
            }

            FloorSlopeOutline drain = drains[0];
            foreach (FloorSlopeOutline extra in drains.Skip(1))
            {
                issues.Add(FloorIssue.Warning(FloorIssueCode.ExtraDrain, extra.Handle, extra.Loop.Centroid,
                    $"Sloped area {area.Handle} has more than one drain; {extra.Handle} was ignored."));
            }

            // The drain's level, and the edges' from the marks in the area outside the drain.
            bool InDrain(Vector2 p) => drain.Center is Vector2 c
                ? Vector2.Distance(p, c) <= Math.Max(drain.Loop.Area > 0 ? Math.Sqrt(drain.Loop.Area / Math.PI) * 1.5 : 0, 100)
                : drain.Loop.Contains(p, toleranceMm);
            List<LevelMark> drainMarks = marks.Where(m => InDrain(m.PositionMm)).ToList();
            double? drainOffset = LevelMarkPlanner.OffsetOf(drainMarks, datumMm);
            if (drainMarks.Count == 0 || datumMm is null || drainOffset is null)
            {
                issues.Add(FloorIssue.Warning(FloorIssueCode.DrainWithoutLevel, drain.Handle, drain.Loop.Centroid,
                    $"The drain of sloped area {area.Handle} has {(drainMarks.Count == 0 ? "no level mark" : "level marks of different levels")}; " +
                    "put one level mark in it, for example -0.01. The area stays flat."));
                continue;
            }

            List<LevelMark> edgeMarks = marks.Where(m => area.Loop.Contains(m.PositionMm, toleranceMm) && !InDrain(m.PositionMm)).ToList();
            double? edgeOffset = edgeMarks.Count == 0 ? null : LevelMarkPlanner.OffsetOf(edgeMarks, datumMm);
            if (edgeMarks.Count > 0 && edgeOffset is null)
            {
                issues.Add(FloorIssue.Warning(FloorIssueCode.ConflictingLevelMarks, area.Handle, at,
                    $"Sloped area {area.Handle} has level marks of different levels outside its drain; its edges take the room's level."));
            }

            IReadOnlyList<Vector2> drainPoints = drain.Center is Vector2 center ? new[] { center } : drain.Loop.Vertices;
            List<(Vector2 From, Vector2 To)>? creases = Creases(area, drainPoints, lines, issues, toleranceMm);
            if (creases is null)
                continue;

            RoomFinishLabel? label = labels.FirstOrDefault(l => area.Loop.Contains(l.PositionMm, toleranceMm));
            plans.Add(new FloorSlopePlan(area, drain, drainPoints, creases, edgeOffset, drainOffset.Value, label));
        }

        return plans;
    }

    /// <summary>
    /// The creases of an area: the drawn lines from a corner to a drain point, or each corner to its
    /// nearest drain point when none is drawn; <c>null</c> (with an error) when drawn creases cross.
    /// </summary>
    private static List<(Vector2 From, Vector2 To)>? Creases(
        FloorSlopeOutline area, IReadOnlyList<Vector2> drainPoints, IReadOnlyList<FloorSlopeLine> lines,
        ICollection<FloorIssue> issues, double toleranceMm)
    {
        IReadOnlyList<Vector2> corners = area.Loop.Vertices;
        Vector2? Snap(Vector2 p, IReadOnlyList<Vector2> to) =>
            to.Where(q => Vector2.Distance(p, q) <= SnapMm).Select(q => (Vector2?)q).FirstOrDefault();

        var creases = new List<(Vector2 From, Vector2 To)>();
        foreach (FloorSlopeLine line in lines.Where(l => area.Loop.Contains(l.Start, toleranceMm) && area.Loop.Contains(l.End, toleranceMm)))
        {
            Vector2? startCorner = Snap(line.Start, corners), endCorner = Snap(line.End, corners);
            Vector2? startDrain = Snap(line.Start, drainPoints), endDrain = Snap(line.End, drainPoints);
            if (startCorner is Vector2 c1 && endDrain is Vector2 d1)
                creases.Add((c1, d1));
            else if (endCorner is Vector2 c2 && startDrain is Vector2 d2)
                creases.Add((c2, d2));
            else if (!(startCorner is not null && endCorner is not null) && !(startDrain is not null && endDrain is not null))
            {
                // Lines along the area's edges or the drain carry no crease of their own; others are reported.
                issues.Add(FloorIssue.Warning(FloorIssueCode.SlopeLineNotConnected, line.Handle, line.Start,
                    $"Line {line.Handle} in sloped area {area.Handle} does not run from a corner of the area to a corner of the drain and was ignored."));
            }
        }

        if (creases.Count == 0)
        {
            creases.AddRange(corners.Select(c => (c, drainPoints.OrderBy(d => Vector2.Distance(c, d)).First())));
        }
        else if (Cross(creases))
        {
            issues.Add(FloorIssue.Error(FloorIssueCode.SlopeLinesCross, area.Handle, area.Loop.Centroid,
                $"The creases of sloped area {area.Handle} cross each other; the area stays flat."));
            return null;
        }

        return creases;
    }

    /// <summary>Whether two creases cross away from their ends.</summary>
    private static bool Cross(IReadOnlyList<(Vector2 From, Vector2 To)> creases)
    {
        for (int i = 0; i < creases.Count; i++)
        {
            for (int j = i + 1; j < creases.Count; j++)
            {
                (Vector2 p, Vector2 p2) = creases[i];
                (Vector2 q, Vector2 q2) = creases[j];
                Vector2 r = p2 - p, s = q2 - q;
                double d = r.X * s.Y - r.Y * s.X;
                if (Math.Abs(d) < 1e-9)
                    continue;
                double t = ((q - p).X * s.Y - (q - p).Y * s.X) / d;
                double u = ((q - p).X * r.Y - (q - p).Y * r.X) / d;
                if (t > 1e-6 && t < 1 - 1e-6 && u > 1e-6 && u < 1 - 1e-6)
                    return true;
            }
        }

        return false;
    }
}
