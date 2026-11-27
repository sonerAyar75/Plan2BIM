using netDxf;

namespace DxfToRevit.Core.Floors;

/// <summary>
/// Checks the slabs and finishes read from a drawing and works out the screed of every finish.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>Slabs that overlap each other, or finishes that overlap each other, are errors (both are left out).</description></item>
/// <item><description>A finish thicker than the storey build-up is an error; a thin or missing screed is a warning.</description></item>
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

        HashSet<int> overlappingSlabs = FindOverlaps(read.Slabs.Select(s => s.Boundary).ToList());
        foreach (int i in overlappingSlabs.Order())
        {
            SlabModel slab = read.Slabs[i];
            issues.Add(FloorIssue.Error(
                FloorIssueCode.Overlapping,
                slab.Handle,
                slab.Boundary.Outer.Centroid,
                $"Slab {slab.Id} ({slab.SourceLayer}) overlaps another slab and was not imported."));
        }

        List<SlabModel> slabs = read.Slabs.Where((_, i) => !overlappingSlabs.Contains(i)).ToList();

        double? datum = LevelMarkPlanner.Datum(read.LevelMarks);
        (IReadOnlyList<FloorFinishModel> zones, IReadOnlyList<RoomFinishLabel> roomLabels) =
            FloorZonePlanner.Plan(read.Zones, read.Labels, issues, ToleranceMm);

        // Drawn finishes must not overlap each other or a zone; zones are nested by construction.
        HashSet<int> overlappingFinishes = FindOverlaps(read.Finishes.Select(f => f.Boundary).ToList());
        var overlappingZones = new HashSet<FloorFinishModel>();
        for (int i = 0; i < read.Finishes.Count; i++)
        {
            foreach (FloorFinishModel zone in zones.Where(z => Overlap(z.Boundary, read.Finishes[i].Boundary)))
            {
                overlappingFinishes.Add(i);
                overlappingZones.Add(zone);
            }
        }

        var finishes = new List<FloorFinishPlan>();
        List<FloorFinishModel> all = read.Finishes.Concat(zones).ToList();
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
            FloorBuildUp buildUp = _buildUp.ForFinish(finish.FinishThicknessMm, offset);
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

            if (_buildUp.IsScreedTooThin(buildUp))
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.ScreedTooThin, finish.Handle, location,
                    $"{name} leaves {Math.Max(0, buildUp.ScreedThicknessMm) / 10.0:0.#} cm of screed, " +
                    $"less than {_buildUp.MinScreedMm / 10.0:0.#} cm."));
            }

            if (read.Slabs.Count > 0 && !IsOnSlabs(finish.Boundary, read.Slabs))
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

        return new FloorInterpretation(slabs, finishes, issues)
        {
            RoomFinishes = CheckLabels(read, roomLabels, issues),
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
            $"{Math.Max(0, buildUp.TopOffsetMm) / 10.0:0.#} cm above the slab for a {buildUp.FinishThicknessMm / 10.0:0.#} cm finish; " +
            "lower the slab there (a sunken slab), it gets no finish.");

    /// <summary>
    /// Checks the room labels: a label inside a drawn finish outline is not used (the outline is),
    /// and its finish must fit into the build-up like a drawn one.
    /// </summary>
    private List<RoomFinishPlan> CheckLabels(DxfFloorReadResult read, IReadOnlyList<RoomFinishLabel> labels, List<FloorIssue> issues)
    {
        var plans = new List<RoomFinishPlan>();
        foreach (RoomFinishLabel label in labels)
        {
            Vector2 location = label.PositionMm;
            string name = $"Room label {label.Id} ({label.SourceLayer})";

            FloorFinishModel? drawn = read.Finishes.FirstOrDefault(f => f.Boundary.Contains(location, ToleranceMm));
            if (drawn is not null)
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.LabelInDrawnFinish, label.Handle, location,
                    $"{name} stands in the drawn finish {drawn.Id} ({drawn.SourceLayer}); the drawn outline is used."));
                continue;
            }

            FloorBuildUp buildUp = _buildUp.ForFinish(label.FinishThicknessMm);
            if (!buildUp.Fits)
            {
                issues.Add(FloorIssue.Error(
                    FloorIssueCode.FinishThickerThanBuildUp, label.Handle, location,
                    $"{name} is {label.FinishThicknessMm / 10.0:0.#} cm thick, more than the floor build-up " +
                    $"of {_buildUp.BuildUpDepthMm / 10.0:0.#} cm; its room gets no finish."));
                continue;
            }

            if (_buildUp.IsScreedTooThin(buildUp))
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.ScreedTooThin, label.Handle, location,
                    $"{name} leaves {Math.Max(0, buildUp.ScreedThicknessMm) / 10.0:0.#} cm of screed, " +
                    $"less than {_buildUp.MinScreedMm / 10.0:0.#} cm."));
            }

            if (read.Slabs.Count > 0 && !read.Slabs.Any(s => s.Boundary.Contains(location, ToleranceMm)))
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

    /// <summary>Indexes of the boundaries that overlap at least one other boundary.</summary>
    private HashSet<int> FindOverlaps(IReadOnlyList<FloorBoundary> boundaries)
    {
        var result = new HashSet<int>();
        for (int i = 0; i < boundaries.Count; i++)
        {
            for (int j = i + 1; j < boundaries.Count; j++)
            {
                if (Overlap(boundaries[i], boundaries[j]))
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
