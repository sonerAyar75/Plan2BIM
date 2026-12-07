using Plan2BIM.Core.Import;

namespace Plan2BIM.Core.Floors;

/// <summary>Creates the raised floors: their top finish, side cladding and fill body.</summary>
internal sealed class RaisedFloorCreator : FloorPartCreator
{
    /// <summary>Creates the creator.</summary>
    /// <param name="service">Validates the requests and calls the host creators.</param>
    public RaisedFloorCreator(BuildingModelService service)
        : base(service)
    {
    }

    /// <summary>
    /// Creates the raised floors: the top finish at the level of its level marks over the top
    /// outline, with the side cladding along its edges down to the finished floor of the room around
    /// it, and the fill body under it (a concrete body is a slab step, made with the slabs). Each
    /// gets the comment of the room it stands in.
    /// </summary>
    public void Create(
        RoomFinishWork work, RoomPlacement? placement, IReadOnlyList<RoomFinishAssignment> assigned,
        List<FloorCreationResult> results, List<ImportReportSection> sections)
    {
        IReadOnlyList<RaisedFloorPlan> raised = work.Interpretation.RaisedFloors;
        if (raised.Count == 0)
            return;

        var issues = new List<FloorIssue>();
        var planned = new List<(RaisedFloorPlan Plan, FloorBuildUp TopBuildUp, string? Comment, FloorEdgeCladding? Cladding)>();
        var lines = new List<string>();
        foreach (RaisedFloorPlan plan in raised)
        {
            FloorFinishModel top = plan.Top;
            double slabOffset = plan.Step?.Step.TopOffsetMm ?? plan.LevelOffsetMm;
            FloorBuildUp buildUp = work.BuildUp.ForFinish(top.FinishThicknessMm, plan.LevelOffsetMm, slabOffset);
            if (!buildUp.Fits)
            {
                issues.Add(FloorInterpreter.LoweredBelowSlab($"Raised floor {plan.Name}", top.Handle, top.Boundary.Outer.Centroid, buildUp));
                continue;
            }

            issues.AddRange(work.BuildUp.ScreedWarnings(buildUp, $"Raised floor {plan.Name}", top.Handle, top.Boundary.Outer.Centroid));

            // The room around it: its comment, and the finished floor the side cladding stands on.
            RoomOutline? room = RoomAround(placement?.Rooms, top.Boundary.Outer);
            RoomFinishAssignment? owner = room is null ? null : assigned.FirstOrDefault(a => a.Room.Id == room.Id);
            string roomName = owner?.RoomName is { Length: > 0 } n ? n : room?.Name ?? string.Empty;
            string? comment = FloorCreationRequestFactory.Comment(room?.Number, roomName, plan.Name);
            double floorAround = owner?.Finish.BuildUp.TopOffsetMm ?? work.BuildUp.FinishTopOffsetMm;

            FloorEdgeCladding? cladding = null;
            if (plan.Side is FloorFinishModel side)
            {
                double height = buildUp.TopOffsetMm - top.FinishThicknessMm - floorAround;
                if (height > 1)
                {
                    cladding = new FloorEdgeCladding(
                        side.Code, work.Factory.FinishTypeKey(side.Code), side.FinishThicknessMm,
                        top.FinishThicknessMm, height, plan.OverhangMm, side.SourceLayer);
                }
            }

            planned.Add((plan, buildUp, comment, cladding));
            string body = plan.Step is not null
                ? $"concrete {plan.Step.Step.Id} ({plan.Step.Step.SourceLayer})"
                : plan.FillDrawn
                    ? $"fill {plan.FillCode}"
                    : $"fill {plan.FillCode}, worked out from the {(plan.Side is null ? "top" : "side cladding")} (none drawn)";
            lines.Add(
                $"{plan.Name}: top {top.Code} {top.FinishThicknessMm / 10.0:0.#} cm at {work.FormatLevel(plan.LevelOffsetMm)}" +
                (cladding is null
                    ? plan.Side is null ? ", no side cladding" : ", no room for a side cladding"
                    : $", sides {cladding.Code} {cladding.ThicknessMm / 10.0:0.#} cm, {cladding.HeightMm / 10.0:0.#} cm high") +
                $", overhang {plan.OverhangMm / 10.0:0.#} cm" +
                (plan.MortarMm > 0.5 ? $", mortar {plan.MortarMm / 10.0:0.#} cm" : string.Empty) +
                $"; body: {body}" + (comment is null ? "." : $" ({comment})."));
        }

        int existing = CreateNew(work, work.Factory.FromRaised(planned), results);
        lines.Insert(0, $"Raised floors: {planned.Count}" + (existing > 0 ? $" ({existing} floor(s) already in the model)." : "."));
        sections.Add(new ImportReportSection("Raised floors", planned.Count, lines, ImportReportSeverity.Info));
        FloorReportSections.AddSection(sections, "Raised floor warnings", issues, ImportReportSeverity.Warning);
    }
}
