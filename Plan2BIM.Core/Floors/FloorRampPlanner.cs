using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// Finds the ramps drawn on the ramp layer (<c>FLOOR-RAMP</c>): a closed outline is a ramp, the one
/// line in it its running line, and the level marks at the line's two ends its low and high levels.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>The ramp is a plane rising along the running line; which way the line is drawn does not matter.</description></item>
/// <item><description>The body under it: a slab whose outline lies around the ramp (within <see cref="RaisedFloorPlanner.MaxGapMm"/>)
/// slopes with it; else a fill outline (<c>FLOOR-FILL-&lt;material&gt;</c>) under it is a fill sloping on top; else the
/// screed takes up the rise when it can (see <see cref="FloorImportModule"/>).</description></item>
/// <item><description>Checks: steeper than <see cref="MaxSlopePercent"/> is a warning, than <see cref="MaxSlopeLimitPercent"/>
/// an error; narrower than <see cref="MinWidthMm"/> a warning.</description></item>
/// </list>
/// </remarks>
public static class FloorRampPlanner
{
    /// <summary>Steepest slope without a warning: 8 % (TS 9111 for short ramps).</summary>
    public const double MaxSlopePercent = 8.0;

    /// <summary>Steepest slope a ramp is made at: 12 %.</summary>
    public const double MaxSlopeLimitPercent = 12.0;

    /// <summary>Narrowest ramp without a warning: 120 cm.</summary>
    public const double MinWidthMm = 1200.0;

    /// <summary>Distance (mm) within which a running line's end counts as on the ramp's edge.</summary>
    public const double EdgeMm = 5.0;

    /// <summary>Finds the ramps.</summary>
    /// <param name="outlines">Closed outlines on the ramp layers.</param>
    /// <param name="lines">Lines on the ramp layers.</param>
    /// <param name="slabs">Slabs (with the slab steps), for the bodies.</param>
    /// <param name="fills">Fill outlines, for the bodies.</param>
    /// <param name="labels">Labels on finish layers.</param>
    /// <param name="marks">Level marks.</param>
    /// <param name="datumMm">Finished floor of the storey; <c>null</c> without marks.</param>
    /// <param name="issues">Issues to add to.</param>
    /// <param name="toleranceMm">Distance within which a point on an outline counts as inside.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public static IReadOnlyList<FloorRampPlan> Plan(
        IReadOnlyList<FloorSlopeOutline> outlines,
        IReadOnlyList<FloorSlopeLine> lines,
        IReadOnlyList<SlabModel> slabs,
        IReadOnlyList<FloorFillOutline> fills,
        IReadOnlyList<RoomFinishLabel> labels,
        IReadOnlyList<LevelMark> marks,
        double? datumMm,
        ICollection<FloorIssue> issues,
        double toleranceMm = 1.0)
    {
        ArgumentNullException.ThrowIfNull(outlines);
        ArgumentNullException.ThrowIfNull(lines);
        ArgumentNullException.ThrowIfNull(slabs);
        ArgumentNullException.ThrowIfNull(fills);
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(marks);
        ArgumentNullException.ThrowIfNull(issues);

        var plans = new List<FloorRampPlan>();
        foreach (FloorSlopeOutline area in outlines)
        {
            FloorLoop loop = area.Loop;
            Vector2 at = loop.Centroid;
            string name = $"Ramp {area.Handle} ({area.SourceLayer})";
            List<FloorSlopeLine> running = lines
                .Where(l => loop.Contains(l.Start, EdgeMm) && loop.Contains(l.End, EdgeMm))
                .ToList();
            if (running.Count != 1)
            {
                issues.Add(FloorIssue.Error(
                    running.Count == 0 ? FloorIssueCode.RampWithoutLine : FloorIssueCode.ExtraRampLine, area.Handle, at,
                    running.Count == 0
                        ? $"{name} has no running line: draw one line in it from its low end to its high end, with a level mark at each end. It was not made."
                        : $"{name} has {running.Count} lines in it; it needs exactly one running line. It was not made."));
                continue;
            }

            FloorSlopeLine line = running[0];
            if (loop.DistanceToOutline(line.Start) > EdgeMm || loop.DistanceToOutline(line.End) > EdgeMm)
            {
                issues.Add(FloorIssue.Warning(FloorIssueCode.RampLineShort, line.Handle, line.Start,
                    $"The running line of {name} does not reach both ends of the ramp; its ends give the levels, and the slope runs on beyond them."));
            }

            // Each level mark on the ramp belongs to the line end it is nearer to.
            List<LevelMark> onRamp = marks.Where(m => loop.Contains(m.PositionMm, toleranceMm)).ToList();
            List<LevelMark> atStart = onRamp.Where(m => Vector2.Distance(m.PositionMm, line.Start) <= Vector2.Distance(m.PositionMm, line.End)).ToList();
            List<LevelMark> atEnd = onRamp.Except(atStart).ToList();
            double? start = atStart.Count == 0 ? null : LevelMarkPlanner.OffsetOf(atStart, datumMm);
            double? end = atEnd.Count == 0 ? null : LevelMarkPlanner.OffsetOf(atEnd, datumMm);
            if (datumMm is null || start is null || end is null)
            {
                issues.Add(FloorIssue.Error(FloorIssueCode.RampWithoutLevels, area.Handle, at,
                    $"{name} needs one level mark at each end of its running line (for example -0.45 and ±0.00); it was not made."));
                continue;
            }

            if (Math.Abs(end.Value - start.Value) < 0.5)
            {
                issues.Add(FloorIssue.Error(FloorIssueCode.RampFlat, area.Handle, at,
                    $"{name} has the same level at both ends; it was not made. Draw a flat area as a finish instead."));
                continue;
            }

            (Vector2 low, Vector2 high, double lowOffset, double highOffset) = start < end
                ? (line.Start, line.End, start.Value, end.Value)
                : (line.End, line.Start, end.Value, start.Value);

            // Width across the running line.
            Vector2 across = Vector2.Normalize(new Vector2(-(high - low).Y, (high - low).X));
            List<double> spread = loop.Points.Select(p => Vector2.DotProduct(p - low, across)).ToList();
            double width = spread.Max() - spread.Min();

            RoomFinishLabel? label = labels.FirstOrDefault(l => loop.Contains(l.PositionMm, toleranceMm));
            SlabModel? body = slabs
                .Where(s => Around(s.Boundary.Outer, loop, toleranceMm))
                .OrderBy(s => s.Boundary.Outer.Area)
                .FirstOrDefault();
            FloorFillOutline? fill = body is null
                ? fills.Where(f => Around(loop, f.Loop, toleranceMm) || Around(f.Loop, loop, toleranceMm)).FirstOrDefault()
                : null;
            var plan = new FloorRampPlan(area, low, high, lowOffset, highOffset, label, body, fill, width);

            if (plan.SlopePercent > MaxSlopeLimitPercent + 1e-6)
            {
                issues.Add(FloorIssue.Error(FloorIssueCode.RampTooSteep, area.Handle, at,
                    $"{name} rises {plan.SlopePercent:0.#} %, more than {MaxSlopeLimitPercent:0} %; it was not made. Lengthen it or split the rise with a landing."));
                continue;
            }

            if (plan.SlopePercent > MaxSlopePercent + 1e-6)
            {
                issues.Add(FloorIssue.Warning(FloorIssueCode.RampTooSteep, area.Handle, at,
                    $"{name} rises {plan.SlopePercent:0.#} %, more than the {MaxSlopePercent:0} % of an accessible ramp."));
            }

            if (width < MinWidthMm - toleranceMm)
            {
                issues.Add(FloorIssue.Warning(FloorIssueCode.RampNarrow, area.Handle, at,
                    $"{name} is {width / 10.0:0.#} cm wide, narrower than the {MinWidthMm / 10.0:0} cm of an accessible ramp."));
            }

            plans.Add(plan);
        }

        return plans;
    }

    /// <summary>Whether an outline lies around another within <see cref="RaisedFloorPlanner.MaxGapMm"/> all round (or on it).</summary>
    private static bool Around(FloorLoop outer, FloorLoop inner, double toleranceMm) =>
        inner.Points.All(p => outer.Contains(p, toleranceMm)) &&
        outer.Vertices.All(p => inner.DistanceToOutline(p) <= RaisedFloorPlanner.MaxGapMm * Math.Sqrt(2) + toleranceMm);
}
