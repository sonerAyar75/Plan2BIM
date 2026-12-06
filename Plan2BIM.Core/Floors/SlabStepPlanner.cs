using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// Turns holes of slabs into slab steps: parts of the slab lowered (or raised) against the slab
/// around them, such as a sunken wet area or a terrace.
/// </summary>
/// <remarks>
/// A step is drawn as an outline inside a slab, on the slab's layer, where the slab changes level
/// (usually under a wall axis or a door). Without a level in it the outline stays a hole (a shaft,
/// a stair). How far the step drops:
/// <list type="bullet">
/// <item><description>A slab level written in it on the slab layer (<see cref="DxfFloorReadResult.SlabLevels"/>,
/// for example <c>-0.25</c>) gives the drop against the slab around it; the finishes keep the levels of
/// their level marks and the screed takes up the difference, for example a wet area whose slab drops
/// 25 cm for the pipes while its finished floor is 2 cm lower.</description></item>
/// <item><description>Otherwise its level marks (<c>FLOOR-LEVEL</c>) do: the slab drops as far as the
/// lowest finished floor in it drops against the storey, and the screed keeps its usual thickness.</description></item>
/// </list>
/// A step's outline is cut from its slab (it is the hole) and becomes a slab of its own with the
/// slab's layer and thickness, numbered after its slab (<c>S001-1</c>). Slabs of the same layer inside
/// the hole are islands of the step and stay on the storey level. A slab of another layer drawn
/// inside a slab (a 20 cm platform on a 15 cm floor) is a step too, with its own layer and thickness,
/// at the slab's level when no level stands in it; the interpreter cuts it from the slab.
/// </remarks>
public static class SlabStepPlanner
{
    /// <summary>Finds the slab steps among the holes of the slabs.</summary>
    /// <param name="slabs">Slabs that passed the checks.</param>
    /// <param name="slabLevels">Levels written on slab layers.</param>
    /// <param name="levelMarks">Level marks of the drawing.</param>
    /// <param name="datumMm">Finished floor of the storey (<see cref="LevelMarkPlanner.Datum"/>); <c>null</c> without marks.</param>
    /// <param name="issues">Issues to add to: conflicting slab levels, steps at the slab's level, steps deeper than the slab, unused slab levels.</param>
    /// <param name="toleranceMm">Distance within which a level on an outline counts as inside.</param>
    /// <param name="nested">
    /// Slabs of other layers drawn inside a slab, by the handle of the hole cut for them: each becomes a
    /// step with its own layer and thickness, at the slab's level when no level stands in it.
    /// </param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public static IReadOnlyList<SlabStepPlan> Plan(
        IReadOnlyList<SlabModel> slabs,
        IReadOnlyList<LevelMark> slabLevels,
        IReadOnlyList<LevelMark> levelMarks,
        double? datumMm,
        ICollection<FloorIssue> issues,
        double toleranceMm = 1.0,
        IReadOnlyDictionary<string, SlabModel>? nested = null)
    {
        ArgumentNullException.ThrowIfNull(slabs);
        ArgumentNullException.ThrowIfNull(slabLevels);
        ArgumentNullException.ThrowIfNull(levelMarks);
        ArgumentNullException.ThrowIfNull(issues);

        var steps = new List<SlabStepPlan>();
        var usedLevels = new HashSet<LevelMark>();
        foreach (SlabModel slab in slabs)
        {
            int count = 0;
            for (int i = 0; i < slab.Boundary.Holes.Count; i++)
            {
                FloorLoop hole = slab.Boundary.Holes[i];
                string handle = i < slab.HoleHandles.Count ? slab.HoleHandles[i] : slab.Handle;
                SlabModel? inner = nested is not null && nested.TryGetValue(handle, out SlabModel? n) ? n : null;
                List<SlabModel> islands = inner is not null ? new List<SlabModel>() : slabs
                    .Where(s => !ReferenceEquals(s, slab) &&
                                string.Equals(s.SourceLayer, slab.SourceLayer, StringComparison.OrdinalIgnoreCase) &&
                                hole.Encloses(s.Boundary.Outer, toleranceMm))
                    .ToList();
                bool InHole(LevelMark m) =>
                    hole.Contains(m.PositionMm, toleranceMm) &&
                    !islands.Any(s => s.Boundary.Outer.Contains(m.PositionMm, toleranceMm)) &&
                    !(inner?.Boundary.Holes.Any(h => h.ContainsStrictly(m.PositionMm, toleranceMm)) ?? false);

                List<LevelMark> written = slabLevels.Where(InHole).ToList();
                usedLevels.UnionWith(written);
                List<LevelMark> marks = written.Count > 0 || datumMm is null
                    ? new List<LevelMark>()
                    : levelMarks.Where(InHole).ToList();
                if (written.Count == 0 && marks.Count == 0 && inner is null)
                    continue;

                string name = $"Hole {handle} of slab {slab.Id} ({slab.SourceLayer})";
                double drop;
                string source;
                if (written.Count == 0 && marks.Count == 0)
                {
                    drop = 0;
                    source = $"its own layer {inner!.SourceLayer}";
                }
                else if (written.Count > 0)
                {
                    List<double> values = written.Select(m => Math.Round(m.ElevationMm)).Distinct().ToList();
                    if (values.Count > 1)
                    {
                        issues.Add(FloorIssue.Error(
                            FloorIssueCode.ConflictingSlabLevels, handle, hole.Centroid,
                            $"{name} has slab levels of different values ({string.Join(", ", written.Select(m => m.Text).Distinct())}); " +
                            (inner is null ? "it stays a hole and gets no slab." : "it stays at the level of the slab around it.")));
                        if (inner is null)
                            continue;
                        values = new List<double> { 0 };
                    }

                    drop = values[0];
                    source = values[0] == 0 && inner is not null ? $"its own layer {inner.SourceLayer}" : $"slab level {written[0].Text}";
                }
                else
                {
                    LevelMark lowest = marks.OrderBy(m => m.ElevationMm).First();
                    drop = Math.Round(lowest.ElevationMm) - datumMm!.Value;
                    source = $"level mark {lowest.Text}";
                }

                if (Math.Abs(drop) < 0.5 && inner is null)
                {
                    issues.Add(FloorIssue.Warning(
                        FloorIssueCode.SlabStepAtSlabLevel, handle, hole.Centroid,
                        $"{name} has a {source} at the level of the slab around it; it stays a hole. " +
                        "Write the slab level (for example -0.25) on the slab layer in it to lower the slab there."));
                    continue;
                }

                SlabModel step = inner is null
                    ? new SlabModel(
                        $"{slab.Id}-{++count}", slab.SourceLayer, handle,
                        new FloorBoundary(hole, islands.Select(s => s.Boundary.Outer).ToList()), slab.ThicknessMm)
                    {
                        TopOffsetMm = slab.TopOffsetMm + drop
                    }
                    : new SlabModel(inner.Id, inner.SourceLayer, inner.Handle, inner.Boundary, inner.ThicknessMm)
                    {
                        HoleHandles = inner.HoleHandles,
                        TopOffsetMm = slab.TopOffsetMm + drop
                    };
                steps.Add(new SlabStepPlan(step, slab, drop, source));

                // A raised step touches its slab while its own thickness reaches down to the slab top;
                // a lowered one while the slab's thickness reaches down to the step top.
                double reach = drop > 0 ? step.ThicknessMm : slab.ThicknessMm;
                if (Math.Abs(drop) > reach + 1e-6)
                {
                    issues.Add(FloorIssue.Warning(
                        FloorIssueCode.SlabStepDeeperThanSlab, handle, hole.Centroid,
                        $"Slab step {step.Id} is {Math.Abs(drop) / 10.0:0.#} cm {(drop < 0 ? "lower" : "higher")} than " +
                        $"slab {slab.Id}, more than the {reach / 10.0:0.#} cm thickness of {(drop > 0 ? "the step" : "the slab")}: " +
                        "the two parts do not touch; add a beam or an upstand at the edge."));
                }
            }
        }

        foreach (LevelMark level in slabLevels.Where(l => !usedLevels.Contains(l)))
        {
            issues.Add(FloorIssue.Warning(
                FloorIssueCode.SlabLevelOutsideStep, level.Handle, level.PositionMm,
                $"Slab level {level.Text} ({level.SourceLayer}) stands on a slab, not in an outline inside it, " +
                "and was not used; draw the outline of the lowered part on the slab layer around it."));
        }

        return steps;
    }

    /// <summary>
    /// The slab offset under an area: that of the smallest step its outline lies in, 0 off the
    /// steps. An area lying partly on a step gets 0 and the step in <paramref name="across"/>.
    /// </summary>
    /// <param name="steps">Slab steps.</param>
    /// <param name="area">Outline of the area.</param>
    /// <param name="across">The step the area lies partly on; <c>null</c> when it lies on one or off all.</param>
    /// <param name="toleranceMm">Distance within which a point on a step outline counts as on the step.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public static double OffsetUnder(
        IEnumerable<SlabStepPlan> steps, FloorBoundary area, out SlabStepPlan? across, double toleranceMm = 1.0)
    {
        ArgumentNullException.ThrowIfNull(steps);
        ArgumentNullException.ThrowIfNull(area);

        across = null;
        List<SlabStepPlan> all = steps.ToList();
        SlabStepPlan? on = all
            .Where(s => area.Outer.Points.All(p => s.Step.Boundary.Outer.Contains(p, toleranceMm)))
            .OrderBy(s => s.Step.Boundary.Outer.Area)
            .FirstOrDefault();
        if (on is not null)
            return on.Step.TopOffsetMm;

        across = all.FirstOrDefault(s => FloorInterpreter.Overlap(area, new FloorBoundary(s.Step.Boundary.Outer), toleranceMm));
        return 0;
    }

    /// <summary>The slab offset at a point: that of the smallest step it stands on, 0 off the steps.</summary>
    /// <param name="steps">Slab steps.</param>
    /// <param name="point">Point in the plan, in millimetres.</param>
    /// <param name="toleranceMm">Distance within which a point on a step outline counts as on the step.</param>
    /// <exception cref="ArgumentNullException"><paramref name="steps"/> is <c>null</c>.</exception>
    public static double OffsetAt(IEnumerable<SlabStepPlan> steps, Vector2 point, double toleranceMm = 1.0)
    {
        ArgumentNullException.ThrowIfNull(steps);
        return steps
            .Where(s => s.Step.Boundary.Outer.Contains(point, toleranceMm))
            .OrderBy(s => s.Step.Boundary.Outer.Area)
            .Select(s => (double?)s.Step.TopOffsetMm)
            .FirstOrDefault() ?? 0;
    }
}
