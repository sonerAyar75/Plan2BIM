using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Import;

namespace Plan2BIM.Core.Floors;

/// <summary>Creates the sloped areas (showers): finishes falling to a drain.</summary>
internal sealed class FloorSlopeCreator : FloorPartCreator
{
    /// <summary>Creates the creator.</summary>
    /// <param name="service">Validates the requests and calls the host creators.</param>
    public FloorSlopeCreator(BuildingModelService service)
        : base(service)
    {
    }

    /// <summary>
    /// Creates the sloped areas (showers): each a finish floor of its own, from the label in it or
    /// the room's finish, its edges at their level mark (or the room's level) and its top falling to
    /// the drain's level along its creases, the screed taking up the fall.
    /// </summary>
    public void Create(
        RoomFinishWork work, RoomPlacement? placement, IReadOnlyList<RoomFinishAssignment> assigned,
        List<FloorCreationResult> results, List<ImportReportSection> sections)
    {
        IReadOnlyList<FloorSlopePlan> slopes = work.Interpretation.Slopes;
        if (slopes.Count == 0)
            return;

        var issues = new List<FloorIssue>();
        var planned = new List<(FloorSlopePlan Plan, RoomFinishLabel Label, FloorBuildUp BuildUp, double FallMm, string? Comment)>();
        var lines = new List<string>();
        foreach (FloorSlopePlan plan in slopes)
        {
            FloorLoop area = plan.Area.Loop;
            Vector2 at = area.Centroid;
            RoomOutline? room = RoomAround(placement?.Rooms, area);
            RoomFinishAssignment? owner = room is null ? null : assigned.FirstOrDefault(a => a.Room.Id == room.Id);
            RoomFinishLabel? label = plan.Label ?? owner?.Finish.Label;
            if (label is null)
            {
                issues.Add(FloorIssue.Warning(FloorIssueCode.SlopeWithoutFinish, plan.Area.Handle, at,
                    $"Sloped area {plan.Area.Handle} has no label and no room finish around it; put a label on a finish layer in it."));
                continue;
            }

            string name = $"Sloped area {plan.Name}";
            double edge = plan.EdgeOffsetMm ?? owner?.Finish.BuildUp.LevelOffsetMm ?? 0;
            double fall = edge - plan.DrainOffsetMm;
            if (fall <= 0)
            {
                issues.Add(FloorIssue.Warning(FloorIssueCode.SlopeNotDown, plan.Drain.Handle, at,
                    $"The drain of {name} ({LevelMarkParser.Format((work.Interpretation.LevelDatumMm ?? 0) + plan.DrainOffsetMm)}) " +
                    "does not lie below its edges; it stays flat."));
                continue;
            }

            double slabOffset = SlabStepPlanner.OffsetUnder(work.Interpretation.SlabSteps, new FloorBoundary(area), out _);
            FloorBuildUp buildUp = work.BuildUp.ForFinish(label.FinishThicknessMm, edge, slabOffset);
            if (!buildUp.Fits)
            {
                issues.Add(FloorInterpreter.LoweredBelowSlab(name, plan.Area.Handle, at, buildUp));
                continue;
            }

            issues.AddRange(work.BuildUp.ScreedWarnings(buildUp, name, plan.Area.Handle, at));
            double atDrain = buildUp.ScreedThicknessMm - fall;
            if (atDrain < work.BuildUp.MinScreedMm - 1e-6)
            {
                issues.Add(FloorIssue.Warning(FloorIssueCode.ScreedTooThin, plan.Drain.Handle, plan.Drain.Loop.Centroid,
                    $"{name} leaves {Math.Max(0, atDrain) / 10.0:0.#} cm of screed at its drain, less than {work.BuildUp.MinScreedMm / 10.0:0.#} cm."));
                if (atDrain < 0)
                    continue;
            }

            IReadOnlyList<double> percent = plan.SlopesPercent(fall);
            if (percent.Min() < 1 - 1e-6 || percent.Max() > 3 + 1e-6)
            {
                issues.Add(FloorIssue.Warning(FloorIssueCode.SlopeOutOfRange, plan.Area.Handle, at,
                    $"{name} falls {percent.Min():0.#}–{percent.Max():0.#} %; showers usually fall 1–2 % (gentler drains slowly, steeper is slippery)."));
            }

            string roomName = owner?.RoomName is { Length: > 0 } n ? n : room?.Name ?? string.Empty;
            string? comment = FloorCreationRequestFactory.Comment(room?.Number, roomName, plan.Name);
            planned.Add((plan, label, buildUp, fall, comment));
            double datum = work.Interpretation.LevelDatumMm ?? 0;
            lines.Add(
                $"{plan.Name}: {label.Code} {label.FinishThicknessMm / 10.0:0.#} cm, edges {LevelMarkParser.Format(datum + edge)}, " +
                $"drain {LevelMarkParser.Format(datum + plan.DrainOffsetMm)}, slope {percent.Min():0.#}–{percent.Max():0.#} %, " +
                $"screed {buildUp.ScreedThicknessMm / 10.0:0.#} → {atDrain / 10.0:0.#} cm" + (comment is null ? "." : $" ({comment})."));
        }

        int existing = CreateNew(work, work.Factory.FromSlopes(planned), results);
        lines.Insert(0, $"Sloped areas: {planned.Count}" + (existing > 0 ? $" ({existing} already in the model)." : "."));
        sections.Add(new ImportReportSection("Sloped floors", planned.Count, lines, ImportReportSeverity.Info));
        FloorReportSections.AddSection(sections, "Sloped floor warnings", issues, ImportReportSeverity.Warning);
    }
}
