using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Import;

namespace Plan2BIM.Core.Floors;

/// <summary>Creates the ramps: the sloping finish over each, and a fill body under it.</summary>
internal sealed class FloorRampCreator : FloorPartCreator
{
    /// <summary>Creates the creator.</summary>
    /// <param name="service">Validates the requests and calls the host creators.</param>
    public FloorRampCreator(BuildingModelService service)
        : base(service)
    {
    }

    /// <summary>
    /// Creates the ramps: the finish over each, sloping with its slab or fill body, or with its top
    /// shaped over a flat screed bottom when it has no body and the rise fits into the screed; a
    /// fill body under it. Each gets the comment of the room it lies in (or its own name).
    /// </summary>
    public void Create(
        RoomFinishWork work, RoomPlacement? placement, IReadOnlyList<RoomFinishAssignment> assigned,
        List<FloorCreationResult> results, List<ImportReportSection> sections)
    {
        IReadOnlyList<FloorRampPlan> ramps = work.Interpretation.Ramps;
        if (ramps.Count == 0)
            return;

        var issues = new List<FloorIssue>();
        var planned = new List<(FloorRampPlan Plan, RoomFinishLabel Label, FloorBuildUp BuildUp, string? Comment, bool InScreed)>();
        var lines = new List<string>();
        double datum = work.Interpretation.LevelDatumMm ?? 0;
        foreach (FloorRampPlan plan in ramps)
        {
            FloorLoop area = plan.Area.Loop;
            Vector2 at = area.Centroid;
            RoomOutline? room = RoomAround(placement?.Rooms, area);
            RoomFinishAssignment? owner = room is null ? null : assigned.FirstOrDefault(a => a.Room.Id == room.Id);
            RoomFinishLabel? label = plan.Label ?? owner?.Finish.Label;
            string name = $"Ramp {plan.Name}";
            if (label is null)
            {
                issues.Add(FloorIssue.Warning(FloorIssueCode.SlopeWithoutFinish, plan.Area.Handle, at,
                    $"{name} has no label and no room finish around it; put a label on a finish layer on it."));
                continue;
            }

            // On a body the finish keeps its build-up all along; without one the screed takes up the rise.
            bool inScreed = plan.Body is null && plan.Fill is null;
            double slabUnder = SlabStepPlanner.OffsetUnder(work.Interpretation.SlabSteps, new FloorBoundary(area), out _);
            FloorBuildUp buildUp = inScreed
                ? work.BuildUp.ForFinish(label.FinishThicknessMm, plan.HighOffsetMm, slabUnder)
                : work.BuildUp.ForFinish(label.FinishThicknessMm, plan.LowOffsetMm, plan.LowOffsetMm);
            if (inScreed && (!buildUp.Fits || buildUp.ScreedThicknessMm - plan.RiseMm < -1e-6))
            {
                issues.Add(FloorIssue.Error(FloorIssueCode.RampNeedsBody, plan.Area.Handle, at,
                    $"{name} rises {plan.RiseMm / 10.0:0.#} cm, more than its screed can take; draw a slab " +
                    "(FLOOR-STRUCTURAL-<cm>) or a fill (FLOOR-FILL-<material>) outline under it. It was not made."));
                continue;
            }

            if (plan.Fill is not null && plan.Body is null && plan.LowOffsetMm <= 0)
            {
                issues.Add(FloorIssue.Error(FloorIssueCode.RampNeedsBody, plan.Fill.Handle, at,
                    $"{name} reaches down to the slab or below at its low end, where a fill has no thickness; " +
                    "draw a slab outline under it instead. It was not made."));
                continue;
            }

            if (inScreed)
                issues.AddRange(work.BuildUp.ScreedWarnings(buildUp, name, plan.Area.Handle, at));

            string roomName = owner?.RoomName is { Length: > 0 } n ? n : room?.Name ?? string.Empty;
            string? comment = FloorCreationRequestFactory.Comment(room?.Number, roomName, plan.Name);
            planned.Add((plan, label, buildUp, comment, inScreed));
            string body = plan.Body is not null ? $"slab {plan.Body.Id} sloping with it"
                : plan.Fill is not null ? $"fill {plan.Fill.Code}"
                : $"none, the screed takes up the rise ({buildUp.ScreedThicknessMm / 10.0:0.#} → {(buildUp.ScreedThicknessMm - plan.RiseMm) / 10.0:0.#} cm)";
            lines.Add(
                $"{plan.Name}: {LevelMarkParser.Format(datum + plan.LowOffsetMm)} → {LevelMarkParser.Format(datum + plan.HighOffsetMm)}, " +
                $"{plan.SlopePercent:0.#} %, {plan.LengthMm / 1000.0:0.##} m long, {plan.WidthMm / 10.0:0.#} cm wide, {label.Code}; body: {body}" +
                (comment is null ? "." : $" ({comment})."));
        }

        int existing = CreateNew(work, work.Factory.FromRamps(planned), results);
        lines.Insert(0, $"Ramps: {planned.Count}" + (existing > 0 ? $" ({existing} floor(s) already in the model)." : "."));
        sections.Add(new ImportReportSection("Ramps", planned.Count, lines, ImportReportSeverity.Info));
        FloorReportSections.AddSection(sections, "Ramp warnings", issues.Where(i => i.Severity == FloorIssueSeverity.Warning).ToList(), ImportReportSeverity.Warning);
        FloorReportSections.AddSection(sections, "Ramps not made", issues.Where(i => i.Severity == FloorIssueSeverity.Error).ToList(), ImportReportSeverity.Error);
    }
}
