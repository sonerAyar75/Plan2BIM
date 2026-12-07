using Plan2BIM.Core.Import;
using static Plan2BIM.Core.Floors.FloorOutlineCuts;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// Creates the finish floors of the rooms given a finish by their room labels, and of the slab
/// steps inside them, at the level of their level marks; names the rooms and lists their finishes.
/// </summary>
internal sealed class RoomFinishCreator : FloorPartCreator
{
    private readonly IRoomHost? _rooms;

    /// <summary>Creates the creator.</summary>
    /// <param name="service">Validates the requests and calls the host creators.</param>
    /// <param name="rooms">Rooms of the host model; without it the labels are not used.</param>
    public RoomFinishCreator(BuildingModelService service, IRoomHost? rooms)
        : base(service)
    {
        _rooms = rooms;
    }

    /// <summary>
    /// Matches the labels to the placed rooms and creates the finish floors of the rooms and of the
    /// slab steps inside them; returns the rooms that have a finish now and those step parts.
    /// </summary>
    public (IReadOnlyList<RoomFinishAssignment> Rooms, IReadOnlyList<RoomFinishAssignment> Parts) Create(
        RoomFinishWork work, RoomPlacement? placement, IReadOnlyList<FloorFinishPlan> zones,
        List<FloorCreationResult> results, List<ImportReportSection> sections)
    {
        if (_rooms is null || placement is null)
        {
            sections.Add(new ImportReportSection("Room finishes", work.Interpretation.RoomFinishes.Count,
                new[] { "Rooms are not available here; the room labels were not used." }, ImportReportSeverity.Error));
            return (Array.Empty<RoomFinishAssignment>(), Array.Empty<RoomFinishAssignment>());
        }

        // Slab steps inside a room (a platform, a pit) get a finish of their own; a label standing on
        // one is the step's, not the room's.
        List<(RoomOutline Room, SlabStepPlan Step)> islands = StepsInRooms(
            placement.Rooms, work.Interpretation.SlabSteps.Where(s => !work.Interpretation.RaisedFloors.Any(r => r.Step == s)).ToList(), zones);
        List<RoomFinishPlan> onIslands = work.Interpretation.RoomFinishes
            .Where(l => islands.Any(i => i.Step.Step.Boundary.Outer.Contains(l.Label.PositionMm, 1.0)))
            .ToList();
        RoomFinishMatch found = new RoomFinishMatcher().Match(
            placement.Rooms, work.Interpretation.RoomFinishes.Except(onIslands).ToList(), work.DrawnFinishes);
        var levelIssues = new List<FloorIssue>();

        // The room's finish is laid around its zones and its steps: the outermost ones in it are cut out.
        List<RoomFinishAssignment> cut = found.Assignments
            .Select(a => a with
            {
                Room = a.Room with
                {
                    Boundary = CutLoops(
                        CutZones(a.Room.Boundary, zones),
                        islands.Where(i => i.Room.Id == a.Room.Id).Select(i => i.Step.Step.Boundary.Outer)
                            .Concat(RaisedIn(a.Room.Boundary.Outer, work.Interpretation.RaisedFloors).Select(r => r.FootOutline))
                            .Concat(work.Interpretation.Slopes.Select(s => s.Area.Loop).Where(l => a.Room.Boundary.Outer.Encloses(l, 1.0)))
                            .Concat(work.Interpretation.Ramps.Select(r => r.Area.Loop).Where(l => a.Room.Boundary.Outer.Encloses(l, 1.0))))
                }
            })
            .ToList();
        RoomFinishMatch match = found with { Assignments = ApplyLevels(work, cut, levelIssues) };
        List<(RoomFinishAssignment Part, string? Comment)> parts = PlanStepParts(work, islands, found.Assignments, onIslands, levelIssues);

        IReadOnlyList<FloorCreationRequest> requests = work.Factory.FromRooms(match.Assignments)
            .Concat(work.Factory.FromRoomParts(parts))
            .ToList();
        var finished = new HashSet<string>(StringComparer.Ordinal);
        if (work.Existing is not null)
        {
            ExistingSplit<FloorCreationRequest> split = ExistingElementMatcher.Split(requests, r => r.Id, work.Existing.FindFloor);
            finished.UnionWith(split.Existing.Keys);
            requests = split.New;
        }

        int existing = finished.Count;
        IReadOnlyList<FloorCreationResult> created = Service.CreateFloors(requests);
        results.AddRange(created);
        finished.UnionWith(created.Where(r => r.Success).Select(r => r.RequestId));
        List<RoomFinishAssignment> madeParts = parts.Select(p => p.Part)
            .Where(p => finished.Contains(FloorCreationRequestFactory.RoomFinishId(p.Room.Id)))
            .ToList();

        // Rooms whose finish is in the model are described; a room whose finish failed is left as it was.
        var notes = new List<string>(placement.Notes);
        foreach (RoomFinishAssignment assignment in match.Assignments)
        {
            if (!finished.Contains(FloorCreationRequestFactory.RoomFinishId(assignment.Room.Id)))
                continue;

            string? note = _rooms.DescribeRoom(assignment.Room.Id, new RoomDescription(
                assignment.RoomName, FinishList(assignment, zones, madeParts, work.Interpretation.RaisedFloors, work.Interpretation.Slopes)));
            if (note is not null)
                notes.Add($"Room {assignment.Room.Id}: {note}");
        }

        var lines = new List<string>
        {
            $"Rooms on the level: {placement.Rooms.Count} ({placement.CreatedRooms} placed now), " +
            $"separation lines drawn: {placement.CreatedSeparations}.",
            $"Rooms given a finish: {match.Assignments.Count}" +
            (existing > 0 ? $", of which {existing} already had it in the model." : ".")
        };
        lines.AddRange(parts.Select(p =>
            $"{p.Part.Room.Id}: {p.Part.Finish.Label.Code} on the slab step, {p.Part.Room.Boundary.Area / 1e6:0.00} m²" +
            (p.Comment is null ? "." : $" ({p.Comment}).")));
        lines.AddRange(notes);
        sections.Add(new ImportReportSection("Room finishes", match.Assignments.Count, lines, ImportReportSeverity.Info));
        sections.AddRange(FloorReportSections.IssueSections(match.Issues.Concat(levelIssues).ToList())
            .Select(s => s with { Title = "Room " + s.Title.ToLowerInvariant() }));
        return (match.Assignments.Where(a => finished.Contains(FloorCreationRequestFactory.RoomFinishId(a.Room.Id))).ToList(), madeParts);
    }

    /// <summary>
    /// The finishes of the slab steps inside rooms: each takes the label standing on it, or else
    /// the finish of its room, at the level of the level marks on it, with its screed measured from
    /// the step. Its comment is the room's with the label's text (or the step's id) after a dash.
    /// A step whose room has no finish and that has no label of its own gets none.
    /// </summary>
    private static List<(RoomFinishAssignment Part, string? Comment)> PlanStepParts(
        RoomFinishWork work, IReadOnlyList<(RoomOutline Room, SlabStepPlan Step)> islands,
        IReadOnlyList<RoomFinishAssignment> rooms, IReadOnlyList<RoomFinishPlan> onIslands, List<FloorIssue> issues)
    {
        List<LevelMark> marks = work.RoomMarks();
        var parts = new List<(RoomFinishAssignment Part, string? Comment)>();
        foreach ((RoomOutline room, SlabStepPlan step) in islands)
        {
            var outline = new FloorBoundary(step.Step.Boundary.Outer);
            RoomFinishAssignment? owner = rooms.FirstOrDefault(r => r.Room.Id == room.Id);
            RoomFinishPlan? own = onIslands.FirstOrDefault(l => outline.Contains(l.Label.PositionMm, 1.0));
            RoomFinishLabel? label = own?.Label ?? owner?.Finish.Label;
            if (label is null)
                continue;

            string name = $"Slab step {step.Step.Id} in room {room.Id}";
            double offset = FloorInterpreter.LevelOffset(
                outline, name, marks, work.Interpretation.LevelDatumMm, label.Handle, outline.Outer.Centroid, issues);
            FloorBuildUp buildUp = work.BuildUp.ForFinish(label.FinishThicknessMm, offset, step.Step.TopOffsetMm);
            if (!buildUp.Fits)
            {
                issues.Add(FloorInterpreter.LoweredBelowSlab(name, label.Handle, outline.Outer.Centroid, buildUp));
                continue;
            }

            issues.AddRange(work.BuildUp.ScreedWarnings(buildUp, name, label.Handle, outline.Outer.Centroid));
            string roomName = owner?.RoomName is { Length: > 0 } n ? n : room.Name;
            string partName = own is not null && own.Label.RoomName.Length > 0 ? own.Label.RoomName : step.Step.Id;
            var part = new RoomFinishAssignment(
                room with { Id = $"{room.Id}-{step.Step.Id}", Boundary = outline }, new RoomFinishPlan(label, buildUp), roomName);
            parts.Add((part, FloorCreationRequestFactory.Comment(room.Number, roomName, partName)));
        }

        return parts;
    }

    /// <summary>
    /// Raises or lowers the rooms by the level marks standing in them (marks in drawn finishes belong
    /// to those) and lays them on the slab step they lie on: the screed takes up the difference. A
    /// room lowered so far that its finish does not fit above the slab gets no finish.
    /// </summary>
    private static List<RoomFinishAssignment> ApplyLevels(
        RoomFinishWork work, IReadOnlyList<RoomFinishAssignment> assignments, List<FloorIssue> issues)
    {
        List<LevelMark> marks = work.RoomMarks();
        var result = new List<RoomFinishAssignment>();
        foreach (RoomFinishAssignment assignment in assignments)
        {
            RoomFinishLabel label = assignment.Finish.Label;
            string name = $"Room {assignment.Room.Id}";
            double offset = FloorInterpreter.LevelOffset(
                assignment.Room.Boundary, name, marks, work.Interpretation.LevelDatumMm, label.Handle, label.PositionMm, issues);
            double slabOffset = SlabStepPlanner.OffsetUnder(
                work.Interpretation.SlabSteps, assignment.Room.Boundary, out SlabStepPlan? across);
            if (across is not null)
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.FinishAcrossSlabStep, label.Handle, label.PositionMm,
                    $"{name} lies partly on slab step {across.Step.Id} and partly beside it; its screed is worked out " +
                    "on the slab around the step. Draw the step outline along the room's walls."));
            }

            if (offset == 0 && slabOffset == 0 && assignment.Finish.BuildUp.SlabOffsetMm == 0)
            {
                result.Add(assignment);
                continue;
            }

            FloorBuildUp buildUp = work.BuildUp.ForFinish(label.FinishThicknessMm, offset, slabOffset);
            if (!buildUp.Fits)
            {
                issues.Add(FloorInterpreter.LoweredBelowSlab(name, label.Handle, label.PositionMm, buildUp));
                continue;
            }

            issues.AddRange(work.BuildUp.ScreedWarnings(buildUp, name, label.Handle, label.PositionMm));
            result.Add(assignment with { Finish = assignment.Finish with { BuildUp = buildUp } });
        }

        return result;
    }

    /// <summary>
    /// The room's floor finishes for its <c>Floor Finish</c>: the codes of its own finish and of its
    /// zones, of the slab steps and of the raised floors in it, largest area first, for example <c>LAMINATE / CARPET / MARBLE</c>.
    /// </summary>
    private static string FinishList(
        RoomFinishAssignment room, IReadOnlyList<FloorFinishPlan> zones, IReadOnlyList<RoomFinishAssignment> parts,
        IReadOnlyList<RaisedFloorPlan> raised, IReadOnlyList<FloorSlopePlan> slopes)
    {
        var areas = new List<(string Code, double Area)> { (room.Finish.Label.Code, room.Room.Boundary.Area) };
        areas.AddRange(ZonesIn(room.Room.Boundary.Outer, zones).Select(z => (z.Finish.Code, z.Finish.Boundary.Area)));
        areas.AddRange(parts.Where(p => p.Room.Id.StartsWith(room.Room.Id + "-", StringComparison.Ordinal))
            .Select(p => (p.Finish.Label.Code, p.Room.Boundary.Area)));
        areas.AddRange(RaisedIn(room.Room.Boundary.Outer, raised).Select(r => (r.Top.Code, r.Top.Boundary.Area)));
        areas.AddRange(slopes.Where(s => s.Label is not null && room.Room.Boundary.Outer.Encloses(s.Area.Loop, 1.0))
            .Select(s => (s.Label!.Code, s.Area.Loop.Area)));
        return string.Join(" / ", areas
            .GroupBy(a => a.Code, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Sum(a => a.Area))
            .Select(g => g.Key));
    }
}
