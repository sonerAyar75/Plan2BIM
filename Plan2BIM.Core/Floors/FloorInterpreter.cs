using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// Checks the slabs and finishes read from a drawing and works out the screed of every finish.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>Slabs that overlap each other, or finishes that overlap each other, are errors (both are left out).</description></item>
/// <item><description>Nested finish outlines around a body (a raised slab step, a fill outline, another finish outline) are raised floors (<see cref="RaisedFloorPlanner"/>) and not overlaps; the labels on their tops are theirs.</description></item>
/// <item><description>Holes of slabs with a level in them, and slabs of another layer drawn inside a slab, become slab steps (<see cref="SlabStepPlanner"/>); the screed of a finish on a step is measured from the step, and a finish lying partly on one is a warning.</description></item>
/// <item><description>A finish thicker than the storey build-up is an error; a thin, missing or very thick screed is a warning.</description></item>
/// <item><description>A finish that is not entirely on a slab of the drawing is a warning (not checked without slabs, as they may already be in the model).</description></item>
/// <item><description>A finish that runs under a wall is a warning: walls stand on the slab and screed and finish are laid between them.</description></item>
/// <item><description>A room label inside a drawn finish outline is a warning and not used: the drawn outline wins. A label's finish must fit into the build-up like a drawn one.</description></item>
/// <item><description>Zones (<see cref="FloorZonePlanner"/>) and the labels in them become finishes checked like drawn ones, after the drawn finishes; a zone overlapping a drawn finish is an error (both are left out).</description></item>
/// </list>
/// Which room a label belongs to is decided later, once the rooms are known (<see cref="RoomFinishMatcher"/>).
/// Slabs and finishes touching along an edge do not overlap.
/// </remarks>
public sealed class FloorInterpreter
{
    private readonly FloorBuildUpCalculator _buildUp;

    /// <summary>Creates the interpreter.</summary>
    /// <param name="buildUp">Storey build-up.</param>
    /// <exception cref="ArgumentNullException"><paramref name="buildUp"/> is <c>null</c>.</exception>
    public FloorInterpreter(FloorBuildUpCalculator buildUp)
    {
        _buildUp = buildUp ?? throw new ArgumentNullException(nameof(buildUp));
    }

    /// <summary>Distance (mm) within which outlines count as touching rather than overlapping.</summary>
    public double ToleranceMm { get; init; } = 1.0;

    /// <summary>
    /// Distance (mm) a finish may reach into a wall footprint before it counts as running under the
    /// wall, for small drawing inaccuracies at the wall faces.
    /// </summary>
    public double WallToleranceMm { get; init; } = 5.0;

    /// <summary>Checks what the reader found.</summary>
    /// <param name="read">Slabs, finishes and reading issues.</param>
    /// <param name="wallOutlines">Footprints of the walls of the drawing; finishes must not run under them. None when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="read"/> is <c>null</c>.</exception>
    public FloorInterpretation Interpret(DxfFloorReadResult read, IEnumerable<IReadOnlyList<Vector2>>? wallOutlines = null)
    {
        ArgumentNullException.ThrowIfNull(read);

        List<FloorBoundary> walls = (wallOutlines ?? Enumerable.Empty<IReadOnlyList<Vector2>>())
            .Where(o => o.Count >= 3)
            .Select(o => new FloorBoundary(new FloorLoop(o)))
            .ToList();

        var issues = new List<FloorIssue>(read.Issues);

        // A slab of another layer drawn inside a slab is a step of it, not an overlap.
        Dictionary<int, int> parentOf = FindNestedSlabs(read.Slabs);
        HashSet<int> overlappingSlabs = FindOverlaps(
            read.Slabs.Select(s => s.Boundary).ToList(),
            (i, j) => parentOf.GetValueOrDefault(i, -1) == j || parentOf.GetValueOrDefault(j, -1) == i);
        foreach (int i in overlappingSlabs.Order())
        {
            SlabModel slab = read.Slabs[i];
            issues.Add(FloorIssue.Error(
                FloorIssueCode.Overlapping,
                slab.Handle,
                slab.Boundary.Outer.Centroid,
                $"Slab {slab.Id} ({slab.SourceLayer}) overlaps another slab and was not imported."));
        }

        var nested = new Dictionary<string, SlabModel>(StringComparer.Ordinal);
        List<SlabModel> slabs = new();
        for (int i = 0; i < read.Slabs.Count; i++)
        {
            if (overlappingSlabs.Contains(i))
                continue;
            if (parentOf.TryGetValue(i, out int p) && !overlappingSlabs.Contains(p))
            {
                nested[read.Slabs[i].Handle] = read.Slabs[i];
                continue;
            }

            SlabModel slab = read.Slabs[i];
            List<SlabModel> inside = parentOf.Where(c => c.Value == i && !overlappingSlabs.Contains(c.Key))
                .Select(c => read.Slabs[c.Key]).ToList();
            slabs.Add(inside.Count == 0 ? slab : new SlabModel(slab.Id, slab.SourceLayer, slab.Handle,
                new FloorBoundary(slab.Boundary.Outer, slab.Boundary.Holes.Concat(inside.Select(c => c.Boundary.Outer)).ToList()),
                slab.ThicknessMm)
            {
                HoleHandles = slab.HoleHandles.Concat(inside.Select(c => c.Handle)).ToList(),
                TopOffsetMm = slab.TopOffsetMm
            });
        }

        double? datum = LevelMarkPlanner.Datum(read.LevelMarks);
        IReadOnlyList<SlabStepPlan> steps = SlabStepPlanner.Plan(slabs, read.SlabLevels, read.LevelMarks, datum, issues, ToleranceMm, nested);

        // A raised step no thicker than its rise stands on the slab, which is not cut under it.
        var standing = new HashSet<string>(
            steps.Where(s => s.DropMm > 0 && s.Step.ThicknessMm <= s.DropMm + 1e-6).Select(s => s.Step.Handle),
            StringComparer.Ordinal);
        slabs = slabs.Select(s => WithoutHoles(s, standing)).ToList();
        List<SlabModel> allSlabs = slabs.Concat(steps.Select(s => s.Step)).ToList();
        (IReadOnlyList<FloorFinishModel> zones, IReadOnlyList<RoomFinishLabel> roomLabels) =
            FloorZonePlanner.Plan(read.Zones, read.Labels, issues, ToleranceMm);

        // Raised floors take their outlines (top, side cladding) and the labels standing on them, also
        // those of a raised floor that could not be made: such a label never names the room around.
        (IReadOnlyList<RaisedFloorPlan> raised, IReadOnlySet<FloorFinishModel> taken) = RaisedFloorPlanner.Plan(
            read.Finishes, read.Fills, steps, read.Labels, read.LevelMarks, datum, issues, ToleranceMm);
        List<FloorFinishModel> drawn = read.Finishes.Where(f => !taken.Contains(f)).Select(f => Named(f, read.Labels)).ToList();
        roomLabels = roomLabels.Where(l => !taken.Any(f => f.Boundary.Contains(l.PositionMm, ToleranceMm))).ToList();

        // Sloped areas (showers) take the labels standing in them.
        IReadOnlyList<FloorSlopePlan> slopes = FloorSlopePlanner.Plan(read.Slopes, read.SlopeLines, read.Labels, read.LevelMarks, datum, issues, ToleranceMm);
        roomLabels = roomLabels.Where(l => !slopes.Any(s => s.Area.Loop.Contains(l.PositionMm, ToleranceMm))).ToList();

        // Ramps take the labels standing on them; slabs and fills under them are their bodies.
        IReadOnlyList<FloorRampPlan> ramps = FloorRampPlanner.Plan(
            read.Ramps, read.RampLines, allSlabs, read.Fills, read.Labels, read.LevelMarks, datum, issues, ToleranceMm);
        roomLabels = roomLabels.Where(l => !ramps.Any(r => r.Area.Loop.Contains(l.PositionMm, ToleranceMm))).ToList();

        // Drawn finishes must not overlap each other or a zone; zones are nested by construction.
        HashSet<int> overlappingFinishes = FindOverlaps(drawn.Select(f => f.Boundary).ToList());
        var overlappingZones = new HashSet<FloorFinishModel>();
        for (int i = 0; i < drawn.Count; i++)
        {
            foreach (FloorFinishModel zone in zones.Where(z => Overlap(z.Boundary, drawn[i].Boundary)))
            {
                overlappingFinishes.Add(i);
                overlappingZones.Add(zone);
            }
        }

        var finishes = new List<FloorFinishPlan>();
        List<FloorFinishModel> all = drawn.Concat(zones).ToList();
        for (int i = 0; i < all.Count; i++)
        {
            FloorFinishModel finish = all[i];
            Vector2 location = finish.Boundary.Outer.Centroid;
            string name = finish.IsZone
                ? $"Zone {finish.Id} ({finish.SourceLayer}{(finish.ZoneName!.Length > 0 ? ", " + finish.ZoneName : string.Empty)})"
                : $"Finish {finish.Id} ({finish.SourceLayer})";

            if (finish.IsZone ? overlappingZones.Contains(finish) : overlappingFinishes.Contains(i))
            {
                issues.Add(FloorIssue.Error(
                    FloorIssueCode.Overlapping, finish.Handle, location,
                    $"{name} overlaps {(finish.IsZone ? "a drawn finish" : "another finish")} and was not imported."));
                continue;
            }

            double offset = LevelOffset(finish.Boundary, name, read.LevelMarks, datum, finish.Handle, location, issues);
            double slabOffset = SlabStepPlanner.OffsetUnder(steps, finish.Boundary, out SlabStepPlan? across, ToleranceMm);
            if (across is not null)
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.FinishAcrossSlabStep, finish.Handle, location,
                    $"{name} lies partly on slab step {across.Step.Id} and partly beside it; its screed is worked out on the slab around the step. " +
                    "Split it along the step outline."));
            }

            FloorBuildUp buildUp = _buildUp.ForFinish(finish.FinishThicknessMm, offset, slabOffset);
            if (!buildUp.Fits && offset < 0)
            {
                issues.Add(LoweredBelowSlab(name, finish.Handle, location, buildUp));
                continue;
            }

            if (!buildUp.Fits)
            {
                issues.Add(FloorIssue.Error(
                    FloorIssueCode.FinishThickerThanBuildUp, finish.Handle, location,
                    $"{name} is {finish.FinishThicknessMm / 10.0:0.#} cm thick, more than the floor build-up " +
                    $"of {_buildUp.BuildUpDepthMm / 10.0:0.#} cm, and was not imported."));
                continue;
            }

            issues.AddRange(_buildUp.ScreedWarnings(buildUp, name, finish.Handle, location));

            if (read.Slabs.Count > 0 && !IsOnSlabs(finish.Boundary, allSlabs))
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.FinishOutsideSlab, finish.Handle, location,
                    $"{name} is not entirely on a slab."));
            }

            if (walls.Any(w => Overlap(finish.Boundary, w, WallToleranceMm)))
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.FinishUnderWall, finish.Handle, location,
                    $"{name} runs under a wall; draw it between the wall faces."));
            }

            finishes.Add(new FloorFinishPlan(finish, buildUp));
        }

        return new FloorInterpretation(allSlabs, finishes, issues)
        {
            RoomFinishes = CheckLabels(read, drawn, roomLabels, steps, allSlabs, datum, issues),
            DrawnFinishes = drawn,
            RaisedFloors = raised,
            Slopes = slopes,
            Ramps = ramps,
            SlabSteps = steps,
            Separations = read.Separations,
            LevelMarks = read.LevelMarks,
            LevelDatumMm = datum
        };
    }

    /// <summary>
    /// The level offset of an area from its level marks (see <see cref="LevelMarkPlanner"/>); marks of
    /// different levels are a warning and the area stays on the storey's finished floor.
    /// </summary>
    /// <param name="area">Outline of the area.</param>
    /// <param name="name">Name of the area for messages.</param>
    /// <param name="marks">Level marks of the drawing.</param>
    /// <param name="datumMm">Storey datum.</param>
    /// <param name="handle">DXF handle for the issue.</param>
    /// <param name="location">Location for the issue.</param>
    /// <param name="issues">Issues to add to.</param>
    public static double LevelOffset(
        FloorBoundary area, string name, IEnumerable<LevelMark> marks, double? datumMm,
        string? handle, Vector2 location, ICollection<FloorIssue> issues)
    {
        ArgumentNullException.ThrowIfNull(issues);
        IReadOnlyList<LevelMark> inArea = LevelMarkPlanner.MarksIn(area, marks);
        double? offset = LevelMarkPlanner.OffsetOf(inArea, datumMm);
        if (offset is not null)
            return offset.Value;

        issues.Add(FloorIssue.Warning(
            FloorIssueCode.ConflictingLevelMarks, handle, location,
            $"{name} has level marks of different levels ({string.Join(", ", inArea.Select(m => m.Text).Distinct())}); " +
            "it stays on the finished floor of the storey."));
        return 0;
    }

    /// <summary>The error of an area lowered so far that its finish does not fit above the slab.</summary>
    public static FloorIssue LoweredBelowSlab(string name, string? handle, Vector2 location, FloorBuildUp buildUp) =>
        FloorIssue.Error(
            FloorIssueCode.LoweredBelowSlab, handle, location,
            $"{name} is lowered by {-buildUp.LevelOffsetMm / 10.0:0.#} cm, which leaves " +
            $"{Math.Max(0, buildUp.TopOffsetMm - buildUp.SlabOffsetMm) / 10.0:0.#} cm above the slab for a {buildUp.FinishThicknessMm / 10.0:0.#} cm finish; " +
            "it gets no finish. Lower the slab there: draw the outline of the sunken part on the slab layer (a slab step).");

    /// <summary>
    /// Checks the room labels: a label inside a drawn finish outline is not used (the outline is),
    /// and its finish must fit into the build-up like a drawn one.
    /// </summary>
    private List<RoomFinishPlan> CheckLabels(
        DxfFloorReadResult read, IReadOnlyList<FloorFinishModel> drawn, IReadOnlyList<RoomFinishLabel> labels, IReadOnlyList<SlabStepPlan> steps,
        IReadOnlyList<SlabModel> slabs, double? datum, List<FloorIssue> issues)
    {
        var plans = new List<RoomFinishPlan>();
        foreach (RoomFinishLabel label in labels)
        {
            Vector2 location = label.PositionMm;
            string name = $"Room label {label.Id} ({label.SourceLayer})";

            // A label in a drawn finish of the same finish names it; one of another finish is reported.
            FloorFinishModel? inDrawn = drawn.FirstOrDefault(f => f.Boundary.Contains(location, ToleranceMm));
            if (inDrawn is not null)
            {
                if (!string.Equals(inDrawn.Code, label.Code, StringComparison.OrdinalIgnoreCase) || inDrawn.FinishThicknessMm != label.FinishThicknessMm)
                {
                    issues.Add(FloorIssue.Warning(
                        FloorIssueCode.LabelInDrawnFinish, label.Handle, location,
                        $"{name} stands in the drawn finish {inDrawn.Id} ({inDrawn.SourceLayer}) of another finish; the drawn outline is used."));
                }

                continue;
            }

            double slabOffset = SlabStepPlanner.OffsetAt(steps, location, ToleranceMm);
            // On a step the label takes the level of the marks on the step; the room's marks are applied later.
            SlabStepPlan? step = steps
                .Where(s => s.Step.Boundary.Outer.Contains(location, ToleranceMm))
                .OrderBy(s => s.Step.Boundary.Outer.Area)
                .FirstOrDefault();
            double levelOffset = step is null
                ? 0
                : LevelMarkPlanner.OffsetOf(LevelMarkPlanner.MarksIn(new FloorBoundary(step.Step.Boundary.Outer), read.LevelMarks, ToleranceMm), datum) ?? 0;
            FloorBuildUp buildUp = _buildUp.ForFinish(label.FinishThicknessMm, levelOffset, slabOffset);
            if (!buildUp.Fits)
            {
                issues.Add(FloorIssue.Error(
                    FloorIssueCode.FinishThickerThanBuildUp, label.Handle, location,
                    $"{name} is {label.FinishThicknessMm / 10.0:0.#} cm thick, more than the floor build-up " +
                    $"of {_buildUp.BuildUpDepthMm / 10.0:0.#} cm; its room gets no finish."));
                continue;
            }

            // On a slab step the room's level marks decide the screed; it is checked once the rooms are known.
            if (slabOffset == 0)
                issues.AddRange(_buildUp.ScreedWarnings(buildUp, name, label.Handle, location));

            if (read.Slabs.Count > 0 && !slabs.Any(s => s.Boundary.Contains(location, ToleranceMm)))
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.FinishOutsideSlab, label.Handle, location,
                    $"{name} does not stand on a slab."));
            }

            plans.Add(new RoomFinishPlan(label, buildUp));
        }

        return plans;
    }

    /// <summary>Whether every point of the finish outline lies on one of the slabs.</summary>
    private bool IsOnSlabs(FloorBoundary finish, IReadOnlyList<SlabModel> slabs) =>
        finish.Outer.Points.All(p => slabs.Any(s => s.Boundary.Contains(p, ToleranceMm)));

    /// <summary>
    /// The slabs drawn inside a slab of another layer, on its solid part (not in a hole), by index,
    /// with the index of the smallest such slab around each.
    /// </summary>
    private Dictionary<int, int> FindNestedSlabs(IReadOnlyList<SlabModel> slabs)
    {
        var parentOf = new Dictionary<int, int>();
        for (int c = 0; c < slabs.Count; c++)
        {
            FloorLoop inner = slabs[c].Boundary.Outer;
            int parent = Enumerable.Range(0, slabs.Count)
                .Where(p => p != c &&
                            !string.Equals(slabs[p].SourceLayer, slabs[c].SourceLayer, StringComparison.OrdinalIgnoreCase) &&
                            slabs[p].Boundary.Outer.Encloses(inner, ToleranceMm) &&
                            inner.Points.All(pt => slabs[p].Boundary.Contains(pt, ToleranceMm)))
                .OrderBy(p => slabs[p].Boundary.Outer.Area)
                .DefaultIfEmpty(-1)
                .First();
            if (parent >= 0)
                parentOf[c] = parent;
        }

        return parentOf;
    }

    /// <summary>A drawn finish named by the first label of the same finish standing in it, if any.</summary>
    private FloorFinishModel Named(FloorFinishModel finish, IEnumerable<RoomFinishLabel> labels)
    {
        RoomFinishLabel? label = labels.FirstOrDefault(l =>
            l.RoomName.Length > 0 && finish.Boundary.Contains(l.PositionMm, ToleranceMm) &&
            string.Equals(l.Code, finish.Code, StringComparison.OrdinalIgnoreCase) && l.FinishThicknessMm == finish.FinishThicknessMm);
        return label is null
            ? finish
            : new FloorFinishModel(finish.Id, finish.SourceLayer, finish.Handle, finish.Boundary, finish.Code, finish.FinishThicknessMm)
            {
                Name = label.RoomName
            };
    }

    /// <summary>A slab without the holes whose handles are given (filled back in).</summary>
    private static SlabModel WithoutHoles(SlabModel slab, IReadOnlySet<string> handles)
    {
        List<int> keep = Enumerable.Range(0, slab.Boundary.Holes.Count)
            .Where(i => i >= slab.HoleHandles.Count || !handles.Contains(slab.HoleHandles[i]))
            .ToList();
        if (keep.Count == slab.Boundary.Holes.Count)
            return slab;

        return new SlabModel(slab.Id, slab.SourceLayer, slab.Handle,
            new FloorBoundary(slab.Boundary.Outer, keep.Select(i => slab.Boundary.Holes[i]).ToList()), slab.ThicknessMm)
        {
            HoleHandles = keep.Where(i => i < slab.HoleHandles.Count).Select(i => slab.HoleHandles[i]).ToList(),
            TopOffsetMm = slab.TopOffsetMm
        };
    }

    /// <summary>Indexes of the boundaries that overlap at least one other boundary.</summary>
    private HashSet<int> FindOverlaps(IReadOnlyList<FloorBoundary> boundaries, Func<int, int, bool>? allowed = null)
    {
        var result = new HashSet<int>();
        for (int i = 0; i < boundaries.Count; i++)
        {
            for (int j = i + 1; j < boundaries.Count; j++)
            {
                if (allowed?.Invoke(i, j) != true && Overlap(boundaries[i], boundaries[j]))
                {
                    result.Add(i);
                    result.Add(j);
                }
            }
        }

        return result;
    }

    /// <summary>
    /// Whether two floors share area: their outer outlines cross, or a sample point of one (see
    /// <see cref="SamplePoints"/>) lies inside the other, farther than the tolerance from its outlines.
    /// </summary>
    private bool Overlap(FloorBoundary a, FloorBoundary b) => Overlap(a, b, ToleranceMm);

    /// <summary>Whether two floors share area, with outlines closer than <paramref name="toleranceMm"/> counted as touching.</summary>
    internal static bool Overlap(FloorBoundary a, FloorBoundary b, double toleranceMm)
    {
        if (!BoundsOverlap(a.Outer.Points, b.Outer.Points, toleranceMm))
            return false;

        return OutlinesCross(a.Outer.Points, b.Outer.Points, toleranceMm)
               || SamplePoints(b.Outer).Any(p => a.ContainsStrictly(p, toleranceMm))
               || SamplePoints(a.Outer).Any(p => b.ContainsStrictly(p, toleranceMm));
    }

    /// <summary>
    /// Points of a loop that reveal an overlap without crossing edges: its vertices, the middles of
    /// its edges (outlines sharing part of an edge) and its centroid (identical outlines).
    /// </summary>
    private static IEnumerable<Vector2> SamplePoints(FloorLoop loop)
    {
        IReadOnlyList<Vector2> points = loop.Points;
        for (int i = 0; i < points.Count; i++)
        {
            yield return points[i];
            yield return (points[i] + points[(i + 1) % points.Count]) / 2.0;
        }

        yield return loop.Centroid;
    }

    /// <summary>Whether the bounding boxes overlap by more than the tolerance.</summary>
    private static bool BoundsOverlap(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b, double toleranceMm) =>
        a.Max(p => p.X) - toleranceMm > b.Min(p => p.X) &&
        b.Max(p => p.X) - toleranceMm > a.Min(p => p.X) &&
        a.Max(p => p.Y) - toleranceMm > b.Min(p => p.Y) &&
        b.Max(p => p.Y) - toleranceMm > a.Min(p => p.Y);

    /// <summary>Whether an edge of one outline crosses an edge of the other away from their ends.</summary>
    private static bool OutlinesCross(IReadOnlyList<Vector2> a, IReadOnlyList<Vector2> b, double toleranceMm)
    {
        for (int i = 0; i < a.Count; i++)
        {
            Vector2 p = a[i];
            Vector2 r = a[(i + 1) % a.Count] - p;
            double rLength = r.Modulus();
            if (rLength < 1e-9)
                continue;

            for (int j = 0; j < b.Count; j++)
            {
                Vector2 q = b[j];
                Vector2 s = b[(j + 1) % b.Count] - q;
                double sLength = s.Modulus();
                double denominator = Cross(r, s);
                if (sLength < 1e-9 || Math.Abs(denominator) < 1e-9 * rLength * sLength)
                    continue;

                double t = Cross(q - p, s) / denominator;
                double u = Cross(q - p, r) / denominator;
                double tMargin = toleranceMm / rLength;
                double uMargin = toleranceMm / sLength;
                if (t > tMargin && t < 1 - tMargin && u > uMargin && u < 1 - uMargin)
                    return true;
            }
        }

        return false;
    }

    /// <summary>2D cross product.</summary>
    private static double Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
}
