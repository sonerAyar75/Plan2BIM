using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// Finds the raised floors of a drawing (a sculpture base, a stage, a podium) among nested outlines:
/// every line is the finished face of a material, whose thickness, from its layer, is measured back
/// from that face (down from a top, in from a side).
/// </summary>
/// <remarks>
/// A raised floor is a drawn finish outline with, close inside it (within <see cref="MaxGapMm"/>),
/// another finish outline, a raised slab step or a fill outline (<c>FLOOR-FILL-&lt;code&gt;</c>):
/// <list type="bullet">
/// <item><description>Top: the outermost outline, or the one on the layer of the label standing on it when
/// outlines coincide. Its finished floor is the level of the level marks on it.</description></item>
/// <item><description>Side cladding: the other finish outline, its outer face; optional. A gap between it and the
/// body is mortar; a cladding thicker than the gap reaches into the body (a warning).</description></item>
/// <item><description>Body: a raised slab step inside (concrete, <see cref="SlabStepPlanner"/>), else a fill outline
/// inside, else a fill worked out from the side cladding (moved in by its thickness) or the top.</description></item>
/// </list>
/// A single finish outline with nothing inside it is an ordinary finish, raised by its screed as
/// before. Lowered floors (pits) are not handled here.
/// </remarks>
public static class RaisedFloorPlanner
{
    /// <summary>Largest distance (mm) between an outline and the one inside it for them to belong together.</summary>
    public const double MaxGapMm = 100.0;

    /// <summary>Finds the raised floors.</summary>
    /// <param name="finishes">Drawn finish outlines.</param>
    /// <param name="fills">Fill outlines.</param>
    /// <param name="steps">Slab steps.</param>
    /// <param name="labels">Labels on finish layers.</param>
    /// <param name="marks">Level marks.</param>
    /// <param name="datumMm">Finished floor of the storey; <c>null</c> without marks.</param>
    /// <param name="issues">Issues to add to.</param>
    /// <param name="toleranceMm">Distance within which outlines coincide.</param>
    /// <returns>The raised floors, and every finish outline taken by one (also those of raised floors that were not made).</returns>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public static (IReadOnlyList<RaisedFloorPlan> Plans, IReadOnlySet<FloorFinishModel> Taken) Plan(
        IReadOnlyList<FloorFinishModel> finishes,
        IReadOnlyList<FloorFillOutline> fills,
        IReadOnlyList<SlabStepPlan> steps,
        IReadOnlyList<RoomFinishLabel> labels,
        IReadOnlyList<LevelMark> marks,
        double? datumMm,
        ICollection<FloorIssue> issues,
        double toleranceMm = 1.0)
    {
        ArgumentNullException.ThrowIfNull(finishes);
        ArgumentNullException.ThrowIfNull(fills);
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(marks);
        ArgumentNullException.ThrowIfNull(issues);

        var plans = new List<RaisedFloorPlan>();
        var used = new HashSet<FloorFinishModel>();
        foreach (FloorFinishModel outer in finishes.Where(f => f.Boundary.Holes.Count == 0).OrderByDescending(f => f.Boundary.Area))
        {
            if (used.Contains(outer))
                continue;

            FloorLoop loop = outer.Boundary.Outer;
            List<FloorFinishModel> group = finishes
                .Where(f => !used.Contains(f) && f.Boundary.Holes.Count == 0 && (ReferenceEquals(f, outer) || Near(loop, f.Boundary.Outer, toleranceMm)))
                .ToList();
            SlabStepPlan? step = steps
                .Where(s => s.DropMm > 0 && Near(loop, s.Step.Boundary.Outer, toleranceMm))
                .OrderByDescending(s => s.Step.Boundary.Outer.Area)
                .FirstOrDefault();
            FloorFillOutline? fill = fills
                .Where(b => Near(loop, b.Loop, toleranceMm))
                .OrderByDescending(b => b.Loop.Area)
                .FirstOrDefault();
            if (group.Count < 2 && step is null && fill is null)
                continue;

            // The top: on the layer of the label standing on it, else the one outline outside the others.
            RoomFinishLabel? label = labels.FirstOrDefault(l => loop.Contains(l.PositionMm, toleranceMm));
            List<FloorFinishModel> onLabelLayer = label is null
                ? new List<FloorFinishModel>()
                : group.Where(f => string.Equals(f.SourceLayer, label.SourceLayer, StringComparison.OrdinalIgnoreCase)).ToList();
            FloorFinishModel? top = label is not null
                ? onLabelLayer.OrderByDescending(f => f.Boundary.Area).FirstOrDefault()
                : group.Count(f => Coincide(f.Boundary.Outer, loop, toleranceMm)) == 1 ? outer : null;
            if (top is null)
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.RaisedTopUnclear, outer.Handle, loop.Centroid,
                    label is null
                        ? $"Raised floor at {outer.Id} ({outer.SourceLayer}): its outlines coincide and no label tells which is the top; put a label on the top's layer in it."
                        : $"Raised floor at {outer.Id}: the label {label.Id} is on {label.SourceLayer}, but no outline of the raised floor is on that layer."));
                continue;
            }

            List<FloorFinishModel> others = group.Where(f => !ReferenceEquals(f, top)).OrderByDescending(f => f.Boundary.Area).ToList();
            FloorFinishModel? side = others.FirstOrDefault();
            foreach (FloorFinishModel extra in others.Skip(1))
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.ExtraRaisedOutline, extra.Handle, extra.Boundary.Outer.Centroid,
                    $"Outline {extra.Id} ({extra.SourceLayer}) is a third outline of the raised floor {top.Id} and was ignored; a raised floor has a top and one side cladding."));
            }

            used.UnionWith(group);
            string name = label is { RoomName.Length: > 0 } ? label.RoomName : top.Id;

            // The level of the top: its level marks; a concrete step gives its own when it has none.
            List<LevelMark> onTop = LevelMarkPlanner.MarksIn(top.Boundary, marks, toleranceMm).ToList();
            double offset = LevelMarkPlanner.OffsetOf(onTop, datumMm) ?? 0;
            if (onTop.Count == 0 && step is not null)
                offset = step.Step.TopOffsetMm;
            if (offset <= 0)
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.RaisedWithoutLevel, top.Handle, loop.Centroid,
                    $"Raised floor {name} ({top.Id}) has no level mark above the storey's on it; put one on it, for example +0.20. It was not raised."));
                continue;
            }

            // The body: a concrete step, a drawn fill, or a fill worked out from the side cladding or the top.
            FloorLoop body;
            string? fillCode = null;
            bool fillDrawn = false;
            string fillHandle = top.Handle;
            if (step is not null)
            {
                body = step.Step.Boundary.Outer;
            }
            else if (fill is not null)
            {
                body = fill.Loop;
                fillCode = fill.Code;
                fillDrawn = true;
                fillHandle = fill.Handle;
            }
            else
            {
                body = side is null ? loop : Inset(side.Boundary.Outer, side.FinishThicknessMm) ?? side.Boundary.Outer;
                fillCode = "FILL";
            }

            double mortar = 0;
            if (side is not null)
            {
                double band = side.Boundary.Outer.DistanceTo(body);
                mortar = Math.Max(0, band - side.FinishThicknessMm);
                if (band < side.FinishThicknessMm - toleranceMm)
                {
                    issues.Add(FloorIssue.Warning(
                        FloorIssueCode.SideCladdingIntoBody, side.Handle, side.Boundary.Outer.Centroid,
                        $"The side cladding of {name} ({side.SourceLayer}) is {side.FinishThicknessMm / 10.0:0.#} cm thick but drawn " +
                        $"{band / 10.0:0.#} cm outside the body; it reaches into the body. Draw its outline {side.FinishThicknessMm / 10.0:0.#} cm or more outside the body."));
                }
            }

            double overhang = loop.DistanceTo(side?.Boundary.Outer ?? body);
            plans.Add(new RaisedFloorPlan(top, side, label, offset, step, body, fillCode, fillDrawn, fillHandle, overhang, mortar));
        }

        return (plans, used);
    }

    /// <summary>
    /// Whether an outline belongs inside another: it lies inside it (or on it) and the outer one
    /// stays within <see cref="MaxGapMm"/> of it all round.
    /// </summary>
    private static bool Near(FloorLoop outer, FloorLoop inner, double toleranceMm) =>
        inner.Points.All(p => outer.Contains(p, toleranceMm)) &&
        outer.Vertices.All(p => inner.DistanceToOutline(p) <= MaxGapMm * Math.Sqrt(2) + toleranceMm);

    /// <summary>Whether two outlines are the same within the tolerance.</summary>
    private static bool Coincide(FloorLoop a, FloorLoop b, double toleranceMm) =>
        a.Vertices.All(p => b.DistanceToOutline(p) <= toleranceMm) && b.Vertices.All(p => a.DistanceToOutline(p) <= toleranceMm);

    /// <summary>
    /// An outline of straight edges moved in by a distance (each edge parallel to its own); <c>null</c>
    /// for an outline with arcs or one that does not stay valid.
    /// </summary>
    internal static FloorLoop? Inset(FloorLoop loop, double distanceMm)
    {
        if (loop.HasArcs)
            return null;

        IReadOnlyList<Vector2> v = loop.Vertices;
        int n = v.Count;
        double signedArea = 0;
        for (int i = 0; i < n; i++)
            signedArea += v[i].X * v[(i + 1) % n].Y - v[(i + 1) % n].X * v[i].Y;
        double side = signedArea > 0 ? 1 : -1;   // counter-clockwise: the inside is on the left

        var points = new List<Vector2>();
        for (int i = 0; i < n; i++)
        {
            Vector2 a0 = v[(i + n - 1) % n], a1 = v[i], b1 = v[(i + 1) % n];
            Vector2 da = Vector2.Normalize(a1 - a0), db = Vector2.Normalize(b1 - a1);
            var na = new Vector2(-da.Y, da.X) * side * distanceMm;
            var nb = new Vector2(-db.Y, db.X) * side * distanceMm;
            Vector2 p = a1 + na, q = a1 + nb;
            double cross = da.X * db.Y - da.Y * db.X;
            if (Math.Abs(cross) < 1e-9)
            {
                points.Add(p);
                continue;
            }

            double t = ((q - p).X * db.Y - (q - p).Y * db.X) / cross;
            points.Add(p + da * t);
        }

        try
        {
            var inset = new FloorLoop(points);
            return inset.Area > 0 && !inset.IsSelfIntersecting() && loop.Encloses(inset) ? inset : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }
}
