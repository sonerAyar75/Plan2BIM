using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// Structural slabs and floor finishes from the closed outlines of the floor layers
/// (<c>FLOOR-STRUCTURAL-&lt;cm&gt;</c>, <c>FLOOR-FINISH-&lt;code&gt;-&lt;cm&gt;</c>). The slab top is at
/// the level; screed and finish are one floor whose top is the finished floor, level + build-up. Reports the
/// outlines that could not be used and the warnings of the checks.
/// </summary>
/// <remarks>
/// The floors are read from <see cref="AnalyzedDrawing.Plan"/> with <see cref="FloorReader"/>, so
/// the wall analysis does not change. The heights come from <see cref="FloorImportOptions"/>.
/// Room labels (texts on finish layers) give whole rooms of the host model their finish, through
/// <see cref="IRoomHost"/>, once the walls are in the model (see <see cref="Create"/>).
/// </remarks>
public sealed class FloorImportModule : IImportModule
{
    /// <summary>Most issue groups listed per summary section.</summary>
    public const int MaxListedIssueGroups = 8;

    private readonly BuildingModelService _service;
    private readonly FloorReader _reader;
    private readonly IRoomHost? _rooms;
    private AnalyzedDrawing? _readDrawing;
    private FloorReadResult? _read;
    private IReadOnlyList<FloorCreationRequest> _toCreate = Array.Empty<FloorCreationRequest>();
    private IReadOnlyList<ImportReportSection> _sections = Array.Empty<ImportReportSection>();
    private bool _included;
    private RoomFinishWork? _roomWork;

    /// <summary>Creates the module.</summary>
    /// <param name="service">Validates the requests and calls the host creators.</param>
    /// <param name="reader">Reads the floor layers; the standard layer names when <c>null</c>.</param>
    /// <param name="rooms">Rooms of the host model, for room labels; without it labels are not used.</param>
    /// <exception cref="ArgumentNullException"><paramref name="service"/> is <c>null</c>.</exception>
    public FloorImportModule(BuildingModelService service, FloorReader? reader = null, IRoomHost? rooms = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _reader = reader ?? new FloorReader();
        _rooms = rooms;
    }

    /// <inheritdoc />
    public string Name => "Floors";

    /// <inheritdoc />
    public string NoteTitle => "Floor notes";

    /// <inheritdoc />
    public IReadOnlyList<ImportCategory> Categories { get; } =
        new[] { ImportCategories.Slabs, ImportCategories.FloorFinishes };

    /// <inheritdoc />
    /// <remarks>After the walls and the columns, which bound the rooms of room finishes.</remarks>
    public int Order => 250;

    /// <inheritdoc />
    public bool RegenerateAfter => false;

    /// <inheritdoc />
    public int CountInDrawing(ImportCategory category, AnalyzedDrawing drawing)
    {
        FloorReadResult read = Read(drawing);
        return category == ImportCategories.Slabs ? read.Slabs.Count
            : category == ImportCategories.FloorFinishes ? read.Finishes.Count + read.Labels.Count
            : 0;
    }

    /// <summary>The finish codes of a drawing (drawn outlines and room labels), sorted, for the finish type map.</summary>
    /// <param name="drawing">The drawing and its analysis.</param>
    /// <param name="reader">Reads the floor layers; the standard layer names when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="drawing"/> is <c>null</c>.</exception>
    public static IReadOnlyList<string> FinishCodes(AnalyzedDrawing drawing, FloorReader? reader = null)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        FloorReadResult read = (reader ?? new FloorReader()).Read(drawing.Plan);
        return read.Finishes.Select(f => f.Code)
            .Concat(read.Labels.Select(l => l.Code))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(c => c, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <inheritdoc />
    public ImportModulePlan Plan(ImportPlanContext context, ImportBag shared)
    {
        ArgumentNullException.ThrowIfNull(context);

        bool slabs = context.IsIncluded(ImportCategories.Slabs);
        bool finishes = context.IsIncluded(ImportCategories.FloorFinishes);
        _included = slabs || finishes;
        _toCreate = Array.Empty<FloorCreationRequest>();
        _sections = Array.Empty<ImportReportSection>();
        _roomWork = null;
        if (!_included)
            return ImportModulePlan.Nothing;

        FloorImportOptions options = context.Options.GetOrDefault(new FloorImportOptions());
        var interpreter = new FloorInterpreter(new FloorBuildUpCalculator(options.BuildUpDepthMm, options.MinScreedMm));
        FloorReadResult read = Read(context.Drawing);
        FloorInterpretation interpretation = interpreter.Interpret(
            read, context.Drawing.Analysis.WallSolids.Select(w => w.Outline));
        _sections = StepSection(interpretation.SlabSteps, slabs).Concat(IssueSections(interpretation.Issues)).ToList();

        var factory = new FloorCreationRequestFactory(context.Session, options);
        List<FloorCreationRequest> requests = factory
            .FromInterpretation(interpretation)
            .Where(r => r.Kind == FloorLayerKind.Slab ? slabs : finishes)
            .ToList();

        // The rooms are only known once the walls are in the model: room finishes and the thresholds
        // that take their finish are worked out in Create.
        int later = 0;
        if (finishes)
        {
            IReadOnlyList<ThresholdModel> doorways = options.CreateThresholds
                ? new ThresholdPlanner().Doorways(
                    context.Drawing.Analysis.Openings,
                    context.IsIncluded(ImportCategories.Doors),
                    context.IsIncluded(ImportCategories.EmptyOpenings))
                : Array.Empty<ThresholdModel>();
            _roomWork = new RoomFinishWork(
                interpretation, interpretation.DrawnFinishes, factory, context.Session.BaseLevelName,
                context.SkipExisting ? context.Existing : null, doorways,
                new FloorBuildUpCalculator(options.BuildUpDepthMm, options.MinScreedMm),
                string.IsNullOrWhiteSpace(options.ThresholdCode)
                    ? null
                    : (options.ThresholdCode.Trim().ToUpperInvariant(), options.ThresholdThicknessMm),
                options.UseRoomLabels);
            later = (options.UseRoomLabels ? interpretation.RoomFinishes.Count : 0) + doorways.Count +
                    interpretation.Finishes.Count(f => f.Finish.IsZone) +
                    interpretation.RaisedFloors.Sum(r => r.FillCode is null ? 1 : 2) + interpretation.Slopes.Count +
                    interpretation.Ramps.Sum(r => r.Body is null && r.Fill is not null ? 2 : 1);
        }

        if (!context.SkipExisting)
        {
            _toCreate = requests;
            return new ImportModulePlan(requests.Count + later, new Dictionary<ImportCategory, int>())
            {
                ToCreateByCategory = PerCategory(_toCreate, later)
            };
        }

        ExistingSplit<FloorCreationRequest> split =
            ExistingElementMatcher.Split(requests, r => r.Id, context.Existing.FindFloor);
        _toCreate = split.New;
        Dictionary<ImportCategory, int> skipped = requests
            .Where(r => split.Existing.ContainsKey(r.Id))
            .GroupBy(r => CategoryOf(r.Kind))
            .ToDictionary(g => g.Key, g => g.Count());
        return new ImportModulePlan(_toCreate.Count + later, skipped) { ToCreateByCategory = PerCategory(_toCreate, later) };
    }

    /// <summary>
    /// Number of floors per import category; <paramref name="later"/> (room finishes, thresholds,
    /// zones, raised floors, slopes and ramps, worked out while creating) counts as floor finishes.
    /// </summary>
    private static Dictionary<ImportCategory, int> PerCategory(IEnumerable<FloorCreationRequest> requests, int later)
    {
        Dictionary<ImportCategory, int> counts = requests.GroupBy(r => CategoryOf(r.Kind)).ToDictionary(g => g.Key, g => g.Count());
        if (later > 0)
            counts[ImportCategories.FloorFinishes] = counts.GetValueOrDefault(ImportCategories.FloorFinishes) + later;
        return counts;
    }

    /// <inheritdoc />
    /// <remarks>
    /// After the drawn floors, room labels are laid over their rooms: the host places the rooms of
    /// the level (the walls are in the model by now), <see cref="RoomFinishMatcher"/> gives them
    /// their labels, and each room gets a finish floor over its outline, its name and its floor
    /// finish. Then the doorways get their thresholds (<see cref="ThresholdPlanner"/>).
    /// </remarks>
    public ImportModuleResult Create(ImportBag shared)
    {
        var sections = new List<ImportReportSection>(_sections);
        int labels = _roomWork?.Interpretation.RoomFinishes.Count ?? 0;
        List<FloorFinishPlan> zones = _roomWork?.Interpretation.Finishes.Where(f => f.Finish.IsZone).ToList() ?? new List<FloorFinishPlan>();

        // The rooms are placed for the room labels, and to name the room of each zone, drawn finish and the like.
        RoomPlacement? placement = _roomWork is not null && _rooms is not null && _roomWork.UseRoomLabels &&
                                   (labels > 0 || zones.Count > 0 || _roomWork.DrawnFinishes.Count > 0 ||
                                    _roomWork.Interpretation.RaisedFloors.Count > 0 || _roomWork.Interpretation.Slopes.Count > 0 ||
                                    _roomWork.Interpretation.Ramps.Count > 0)
            ? _rooms.PlaceRooms(_roomWork.LevelName, _roomWork.Interpretation.Separations)
            : null;

        var results = new List<FloorCreationResult>(_service.CreateFloors(WithRoomComments(_toCreate, placement)));
        if (_roomWork is not null)
        {
            (IReadOnlyList<RoomFinishAssignment> rooms, IReadOnlyList<RoomFinishAssignment> parts) = labels > 0 && _roomWork.UseRoomLabels
                ? CreateRoomFinishes(_roomWork, placement, zones, results, sections)
                : (Array.Empty<RoomFinishAssignment>(), Array.Empty<RoomFinishAssignment>());
            CreateZones(_roomWork, zones, placement, rooms, results, sections);
            CreateRaised(_roomWork, placement, rooms, results, sections);
            CreateSlopes(_roomWork, placement, rooms, results, sections);
            CreateRamps(_roomWork, placement, rooms, results, sections);
            if (labels > 0 && !_roomWork.UseRoomLabels)
            {
                sections.Add(new ImportReportSection("Room finishes", 0,
                    new[] { $"{labels} room label(s) were not used: room finishes are switched off in the settings." }, ImportReportSeverity.Warning));
            }

            CreateThresholds(_roomWork, rooms, results, sections);
            ReportLevels(_roomWork, rooms.Concat(parts).ToList(), sections);
        }

        return new ImportModuleResult(Name, NoteTitle, _included,
            results.Select(r => new ImportEntry(r.RequestId, r.Success, r.HostElementId, r.Message)).ToList(),
            sections);
    }

    /// <summary>
    /// Places the rooms, matches the labels and creates the finish floors of the rooms and of the
    /// slab steps inside them; returns the rooms that have a finish now and those step parts.
    /// </summary>
    private (IReadOnlyList<RoomFinishAssignment> Rooms, IReadOnlyList<RoomFinishAssignment> Parts) CreateRoomFinishes(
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
        IReadOnlyList<FloorCreationResult> created = _service.CreateFloors(requests);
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
        sections.AddRange(IssueSections(match.Issues.Concat(levelIssues).ToList())
            .Select(s => s with { Title = "Room " + s.Title.ToLowerInvariant() }));
        return (match.Assignments.Where(a => finished.Contains(FloorCreationRequestFactory.RoomFinishId(a.Room.Id))).ToList(), madeParts);
    }

    /// <summary>
    /// The slab steps lying inside a room, each with the smallest room around it; steps a zone is
    /// drawn over are left to the zone, which gives their finish.
    /// </summary>
    private static List<(RoomOutline Room, SlabStepPlan Step)> StepsInRooms(
        IReadOnlyList<RoomOutline> rooms, IReadOnlyList<SlabStepPlan> steps, IReadOnlyList<FloorFinishPlan> zones)
    {
        var islands = new List<(RoomOutline Room, SlabStepPlan Step)>();
        foreach (SlabStepPlan step in steps)
        {
            FloorLoop outline = step.Step.Boundary.Outer;
            if (zones.Any(z => outline.Points.All(p => z.Finish.Boundary.Outer.Contains(p, 1.0))))
                continue;

            RoomOutline? room = rooms
                .Where(r => r.Boundary.Outer.Encloses(outline, 1.0) && !r.Boundary.Holes.Any(h => h.Encloses(outline, 1.0)))
                .OrderBy(r => r.Boundary.Outer.Area)
                .FirstOrDefault();
            if (room is not null)
                islands.Add((room, step));
        }

        return islands;
    }

    /// <summary>A room's outline with outlines inside it cut out (only the outermost ones): slab steps, feet of raised floors.</summary>
    private static FloorBoundary CutLoops(FloorBoundary room, IEnumerable<FloorLoop> loops)
    {
        List<FloorLoop> outlines = loops.ToList();
        List<FloorLoop> outermost = outlines
            .Where(o => !outlines.Any(other => !ReferenceEquals(other, o) && other.Encloses(o, 1.0)))
            .Where(o => !room.Holes.Any(h => h.Encloses(o, 1.0)))
            .ToList();
        return outermost.Count == 0 ? room : new FloorBoundary(room.Outer, room.Holes.Concat(outermost).ToList());
    }

    /// <summary>The raised floors whose top lies inside a room's outline.</summary>
    private static IEnumerable<RaisedFloorPlan> RaisedIn(FloorLoop roomOuter, IEnumerable<RaisedFloorPlan> raised) =>
        raised.Where(r => roomOuter.Encloses(r.Top.Boundary.Outer, 1.0));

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
        List<LevelMark> marks = RoomMarks(work);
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
    /// The requests with the comments of the drawn finishes completed by the room each lies in: its
    /// number and name before the finish's own label (<c>103 Hall - Entrance landing</c>).
    /// </summary>
    private IReadOnlyList<FloorCreationRequest> WithRoomComments(IReadOnlyList<FloorCreationRequest> requests, RoomPlacement? placement)
    {
        if (placement is null || _roomWork is null)
            return requests;

        return requests.Select(r =>
        {
            FloorFinishModel? drawn = r.Kind == FloorLayerKind.Finish
                ? _roomWork.DrawnFinishes.FirstOrDefault(f => f.Id == r.Id)
                : null;
            RoomOutline? room = drawn is null
                ? null
                : placement.Rooms
                    .Where(o => o.Boundary.Outer.Encloses(drawn.Boundary.Outer, 1.0) || o.Boundary.Outer.Points.All(p => drawn.Boundary.Outer.Contains(p, 1.0)))
                    .OrderBy(o => o.Boundary.Outer.Area)
                    .FirstOrDefault();
            return room is null ? r : r.WithComment(FloorCreationRequestFactory.Comment(room.Number, room.Name, drawn!.Name));
        }).ToList();
    }

    /// <summary>The zones lying inside a room's outline (any depth).</summary>
    private static IEnumerable<FloorFinishPlan> ZonesIn(FloorLoop roomOuter, IEnumerable<FloorFinishPlan> zones) =>
        zones.Where(z => roomOuter.Encloses(z.Finish.Boundary.Outer, 1.0));

    /// <summary>
    /// A room's outline with its outermost zones cut out (the zones inside those are cut from them),
    /// besides the columns and shafts it already leaves out.
    /// </summary>
    private static FloorBoundary CutZones(FloorBoundary room, IReadOnlyList<FloorFinishPlan> zones)
    {
        List<FloorFinishPlan> inside = ZonesIn(room.Outer, zones)
            .Where(z => !room.Holes.Any(h => h.Encloses(z.Finish.Boundary.Outer, 1.0)))
            .ToList();
        List<FloorLoop> outermost = inside
            .Where(z => !inside.Any(o => !ReferenceEquals(o, z) && o.Finish.Boundary.Outer.Encloses(z.Finish.Boundary.Outer, 1.0)))
            .Select(z => z.Finish.Boundary.Outer)
            .ToList();
        return outermost.Count == 0 ? room : new FloorBoundary(room.Outer, room.Holes.Concat(outermost).ToList());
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

    /// <summary>
    /// Creates the zones, each with the comment of the room it lies in (its number, name and the
    /// zone's name); a zone in no single room is created without one and reported.
    /// </summary>
    private void CreateZones(
        RoomFinishWork work, IReadOnlyList<FloorFinishPlan> zones, RoomPlacement? placement,
        IReadOnlyList<RoomFinishAssignment> assigned, List<FloorCreationResult> results, List<ImportReportSection> sections)
    {
        if (zones.Count == 0)
            return;

        var issues = new List<FloorIssue>();
        var planned = new List<(FloorFinishPlan Zone, string? Comment)>();
        foreach (FloorFinishPlan zone in zones)
        {
            string? comment = FloorCreationRequestFactory.Comment(null, null, ZoneLabel(zone.Finish));
            if (placement is not null)
            {
                RoomOutline? room = placement.Rooms
                    .Where(r => r.Boundary.Outer.Encloses(zone.Finish.Boundary.Outer, 1.0))
                    .OrderBy(r => r.Boundary.Outer.Area)
                    .FirstOrDefault();
                if (room is null)
                {
                    issues.Add(FloorIssue.Warning(
                        FloorIssueCode.ZoneOutsideRoom, zone.Finish.Handle, zone.Finish.Boundary.Outer.Centroid,
                        $"Zone {zone.Finish.Id} ({zone.Finish.SourceLayer}) does not lie inside one room; " +
                        "the room around it is not cut, so the floors may overlap there."));
                }
                else
                {
                    string name = assigned.FirstOrDefault(a => a.Room.Id == room.Id)?.RoomName is { Length: > 0 } n ? n : room.Name;
                    comment = FloorCreationRequestFactory.Comment(room.Number, name, ZoneLabel(zone.Finish));
                }
            }

            planned.Add((zone, comment));
        }

        IReadOnlyList<FloorCreationRequest> requests = work.Factory.FromZones(planned);
        int existing = 0;
        if (work.Existing is not null)
        {
            ExistingSplit<FloorCreationRequest> split = ExistingElementMatcher.Split(requests, r => r.Id, work.Existing.FindFloor);
            existing = split.Existing.Count;
            requests = split.New;
        }

        results.AddRange(_service.CreateFloors(requests));
        var lines = new List<string>
        {
            $"Zones with a finish of their own: {zones.Count}" + (existing > 0 ? $" ({existing} already in the model)." : ".")
        };
        lines.AddRange(planned.Select(p =>
            $"{p.Zone.Finish.Id}: {p.Zone.Finish.Code}, {p.Zone.Finish.Boundary.Area / 1e6:0.00} m²" +
            (p.Comment is null ? string.Empty : $" ({p.Comment})")));
        sections.Add(new ImportReportSection("Floor zones", zones.Count, lines, ImportReportSeverity.Info));
        AddSection(sections, "Floor zone warnings", issues, ImportReportSeverity.Warning);
    }

    /// <summary>
    /// Creates the raised floors: the top finish at the level of its level marks over the top
    /// outline, with the side cladding along its edges down to the finished floor of the room around
    /// it, and the fill body under it (a concrete body is a slab step, made with the slabs). Each
    /// gets the comment of the room it stands in.
    /// </summary>
    private void CreateRaised(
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
            RoomOutline? room = placement?.Rooms
                .Where(r => r.Boundary.Outer.Encloses(top.Boundary.Outer, 1.0))
                .OrderBy(r => r.Boundary.Outer.Area)
                .FirstOrDefault();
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
                $"{plan.Name}: top {top.Code} {top.FinishThicknessMm / 10.0:0.#} cm at {FormatLevel(work, plan.LevelOffsetMm)}" +
                (cladding is null
                    ? plan.Side is null ? ", no side cladding" : ", no room for a side cladding"
                    : $", sides {cladding.Code} {cladding.ThicknessMm / 10.0:0.#} cm, {cladding.HeightMm / 10.0:0.#} cm high") +
                $", overhang {plan.OverhangMm / 10.0:0.#} cm" +
                (plan.MortarMm > 0.5 ? $", mortar {plan.MortarMm / 10.0:0.#} cm" : string.Empty) +
                $"; body: {body}" + (comment is null ? "." : $" ({comment})."));
        }

        IReadOnlyList<FloorCreationRequest> requests = work.Factory.FromRaised(planned);
        int existing = 0;
        if (work.Existing is not null)
        {
            ExistingSplit<FloorCreationRequest> split = ExistingElementMatcher.Split(requests, r => r.Id, work.Existing.FindFloor);
            existing = split.Existing.Count;
            requests = split.New;
        }

        results.AddRange(_service.CreateFloors(requests));
        lines.Insert(0, $"Raised floors: {planned.Count}" + (existing > 0 ? $" ({existing} floor(s) already in the model)." : "."));
        sections.Add(new ImportReportSection("Raised floors", planned.Count, lines, ImportReportSeverity.Info));
        AddSection(sections, "Raised floor warnings", issues, ImportReportSeverity.Warning);
    }

    /// <summary>
    /// Creates the sloped areas (showers): each a finish floor of its own, from the label in it or
    /// the room's finish, its edges at their level mark (or the room's level) and its top falling to
    /// the drain's level along its creases, the screed taking up the fall.
    /// </summary>
    private void CreateSlopes(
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
            RoomOutline? room = placement?.Rooms
                .Where(r => r.Boundary.Outer.Encloses(area, 1.0))
                .OrderBy(r => r.Boundary.Outer.Area)
                .FirstOrDefault();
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

        IReadOnlyList<FloorCreationRequest> requests = work.Factory.FromSlopes(planned);
        int existing = 0;
        if (work.Existing is not null)
        {
            ExistingSplit<FloorCreationRequest> split = ExistingElementMatcher.Split(requests, r => r.Id, work.Existing.FindFloor);
            existing = split.Existing.Count;
            requests = split.New;
        }

        results.AddRange(_service.CreateFloors(requests));
        lines.Insert(0, $"Sloped areas: {planned.Count}" + (existing > 0 ? $" ({existing} already in the model)." : "."));
        sections.Add(new ImportReportSection("Sloped floors", planned.Count, lines, ImportReportSeverity.Info));
        AddSection(sections, "Sloped floor warnings", issues, ImportReportSeverity.Warning);
    }

    /// <summary>
    /// Creates the ramps: the finish over each, sloping with its slab or fill body, or with its top
    /// shaped over a flat screed bottom when it has no body and the rise fits into the screed; a
    /// fill body under it. Each gets the comment of the room it lies in (or its own name).
    /// </summary>
    private void CreateRamps(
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
            RoomOutline? room = placement?.Rooms
                .Where(r => r.Boundary.Outer.Encloses(area, 1.0))
                .OrderBy(r => r.Boundary.Outer.Area)
                .FirstOrDefault();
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

        IReadOnlyList<FloorCreationRequest> requests = work.Factory.FromRamps(planned);
        int existing = 0;
        if (work.Existing is not null)
        {
            ExistingSplit<FloorCreationRequest> split = ExistingElementMatcher.Split(requests, r => r.Id, work.Existing.FindFloor);
            existing = split.Existing.Count;
            requests = split.New;
        }

        results.AddRange(_service.CreateFloors(requests));
        lines.Insert(0, $"Ramps: {planned.Count}" + (existing > 0 ? $" ({existing} floor(s) already in the model)." : "."));
        sections.Add(new ImportReportSection("Ramps", planned.Count, lines, ImportReportSeverity.Info));
        AddSection(sections, "Ramp warnings", issues.Where(i => i.Severity == FloorIssueSeverity.Warning).ToList(), ImportReportSeverity.Warning);
        AddSection(sections, "Ramps not made", issues.Where(i => i.Severity == FloorIssueSeverity.Error).ToList(), ImportReportSeverity.Error);
    }

    /// <summary>A level offset as the level written in the drawing (<c>+0.20</c>), or in cm without marks.</summary>
    private static string FormatLevel(RoomFinishWork work, double offsetMm) =>
        work.Interpretation.LevelDatumMm is double datum
            ? LevelMarkParser.Format(datum + offsetMm)
            : $"{offsetMm / 10.0:+0.#;-0.#} cm";

    /// <summary>The name of a zone for its comment: its label's text, or its id.</summary>
    private static string ZoneLabel(FloorFinishModel zone) =>
        string.IsNullOrWhiteSpace(zone.ZoneName) ? zone.Id : zone.ZoneName!;

    /// <summary>
    /// Raises or lowers the rooms by the level marks standing in them (marks in drawn finishes belong
    /// to those) and lays them on the slab step they lie on: the screed takes up the difference. A
    /// room lowered so far that its finish does not fit above the slab gets no finish.
    /// </summary>
    private static List<RoomFinishAssignment> ApplyLevels(
        RoomFinishWork work, IReadOnlyList<RoomFinishAssignment> assignments, List<FloorIssue> issues)
    {
        List<LevelMark> marks = RoomMarks(work);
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

    /// <summary>The level marks that do not stand in a drawn finish or a sloped area: those are for the rooms.</summary>
    private static List<LevelMark> RoomMarks(RoomFinishWork work) =>
        work.Interpretation.LevelMarks
            .Where(m => !work.DrawnFinishes.Any(f => f.Boundary.Contains(m.PositionMm, 1.0)) &&
                        !work.Interpretation.Slopes.Any(s => s.Area.Loop.Contains(m.PositionMm, 1.0)) &&
                        !work.Interpretation.Ramps.Any(r => r.Area.Loop.Contains(m.PositionMm, 1.0)))
            .ToList();

    /// <summary>
    /// Reports the storey datum of the level marks, the areas off it and the marks that stand in no
    /// finish area.
    /// </summary>
    private static void ReportLevels(RoomFinishWork work, IReadOnlyList<RoomFinishAssignment> rooms, List<ImportReportSection> sections)
    {
        IReadOnlyList<LevelMark> marks = work.Interpretation.LevelMarks;
        if (marks.Count == 0 || work.Interpretation.LevelDatumMm is not double datum)
            return;

        var areas = work.Interpretation.Finishes
            .Select(f => (Name: $"Finish {f.Finish.Id} ({f.Finish.SourceLayer})", f.Finish.Boundary, f.BuildUp))
            .Concat(work.Interpretation.RaisedFloors.Select(r => (Name: $"Raised floor {r.Name}", r.Top.Boundary,
                BuildUp: work.BuildUp.ForFinish(r.Top.FinishThicknessMm, r.LevelOffsetMm, r.Step?.Step.TopOffsetMm ?? r.LevelOffsetMm))))
            .Concat(work.Interpretation.Ramps.Select(r => (Name: $"Ramp {r.Name}", Boundary: new FloorBoundary(r.Area.Loop),
                BuildUp: work.BuildUp.ForFinish(10, r.HighOffsetMm, r.HighOffsetMm))))
            .Concat(rooms.Select(r => (Name: $"Room {r.Room.Id}" + (r.RoomName.Length > 0 ? $" ({r.RoomName})" : string.Empty),
                r.Room.Boundary, r.Finish.BuildUp)))
            .ToList();

        var lines = new List<string>
        {
            $"Finished floor of the storey: {LevelMarkParser.Format(datum)} (the level written most often, of {marks.Count} level mark(s))."
        };
        foreach (var area in areas.Where(a => Math.Abs(a.BuildUp.LevelOffsetMm) > 1e-6))
        {
            double offset = area.BuildUp.LevelOffsetMm;
            lines.Add($"{area.Name}: {LevelMarkParser.Format(datum + offset)}, {Math.Abs(offset) / 10.0:0.#} cm " +
                      $"{(offset > 0 ? "higher" : "lower")}; screed {area.BuildUp.ScreedThicknessMm / 10.0:0.#} cm.");
        }

        List<LevelMark> unused = marks.Where(m => !areas.Any(a => a.Boundary.Contains(m.PositionMm, 1.0))).ToList();
        sections.Add(new ImportReportSection("Level marks", lines.Count - 1, lines, ImportReportSeverity.Info));
        AddSection(sections, "Level mark warnings", unused.Select(m => FloorIssue.Warning(
            FloorIssueCode.LevelMarkOutsideFinishes, m.Handle, m.PositionMm,
            $"Level mark {m.Text} ({m.SourceLayer}) stands in no finish area and was not used.")).ToList(), ImportReportSeverity.Warning);
    }

    /// <summary>
    /// Creates the thresholds of the doorways: each takes the fixed threshold finish, or the finish
    /// of the room on its swing side (a drawn finish or a room given one by its label), or of the
    /// other side. Doorways without a finish on either side get none.
    /// </summary>
    private void CreateThresholds(
        RoomFinishWork work, IReadOnlyList<RoomFinishAssignment> rooms,
        List<FloorCreationResult> results, List<ImportReportSection> sections)
    {
        if (work.Doorways.Count == 0)
            return;

        (string Code, double ThicknessMm)? FinishAt(Vector2 point)
        {
            FloorFinishPlan? drawn = work.Interpretation.Finishes.FirstOrDefault(f => f.Finish.Boundary.Contains(point));
            if (drawn is not null)
                return (drawn.Finish.Code, drawn.Finish.FinishThicknessMm);
            RoomFinishAssignment? room = rooms.FirstOrDefault(r => r.Room.Boundary.Contains(point));
            return room is null ? null : (room.Finish.Label.Code, room.Finish.Label.FinishThicknessMm);
        }

        // A threshold lies at the level of the side whose finish it takes (the swing side first).
        double LevelAt(Vector2 point) =>
            work.Interpretation.Finishes.FirstOrDefault(f => f.Finish.Boundary.Contains(point))?.BuildUp.LevelOffsetMm
            ?? rooms.FirstOrDefault(r => r.Room.Boundary.Contains(point))?.Finish.BuildUp.LevelOffsetMm
            ?? 0;

        var planned = new List<(ThresholdModel Doorway, string Code, FloorBuildUp BuildUp)>();
        var lines = new List<string>();
        int bare = 0;
        foreach (ThresholdModel doorway in work.Doorways)
        {
            (string Code, double ThicknessMm)? finish = ThresholdPlanner.FinishOf(doorway, FinishAt, work.ThresholdFinish);
            if (finish is null)
            {
                bare++;
                continue;
            }

            if (!(finish.Value.ThicknessMm > 0))
            {
                lines.Add($"{doorway.OpeningId}: the threshold finish {finish.Value.Code} has no thickness; no threshold.");
                continue;
            }

            Vector2 side = FinishAt(doorway.SwingPointMm) is not null ? doorway.SwingPointMm : doorway.OtherPointMm;
            double offset = LevelAt(side);
            FloorBuildUp buildUp = work.BuildUp.ForFinish(
                finish.Value.ThicknessMm, offset, SlabStepPlanner.OffsetAt(work.Interpretation.SlabSteps, side));
            if (!buildUp.Fits)
            {
                lines.Add($"{doorway.OpeningId}: the threshold finish {finish.Value.Code} is thicker than the build-up; no threshold.");
                continue;
            }

            planned.Add((doorway, finish.Value.Code, buildUp));
        }

        IReadOnlyList<FloorCreationRequest> requests = work.Factory.FromThresholds(planned);
        int existing = 0;
        if (work.Existing is not null)
        {
            ExistingSplit<FloorCreationRequest> split = ExistingElementMatcher.Split(requests, r => r.Id, work.Existing.FindFloor);
            existing = split.Existing.Count;
            requests = split.New;
        }

        results.AddRange(_service.CreateFloors(requests));
        lines.Insert(0,
            $"Doorways: {work.Doorways.Count}, given a threshold: {planned.Count}" +
            (existing > 0 ? $" ({existing} already in the model)" : string.Empty) +
            (bare > 0 ? $", without a finish on either side: {bare}." : "."));
        sections.Add(new ImportReportSection("Thresholds", planned.Count, lines, ImportReportSeverity.Info));
    }

    /// <summary>What <see cref="Plan"/> prepared for the room finishes and thresholds, used in <see cref="Create"/>.</summary>
    private sealed record class RoomFinishWork(
        FloorInterpretation Interpretation,
        IReadOnlyList<FloorFinishModel> DrawnFinishes,
        FloorCreationRequestFactory Factory,
        string? LevelName,
        ExistingElementMatcher? Existing,
        IReadOnlyList<ThresholdModel> Doorways,
        FloorBuildUpCalculator BuildUp,
        (string Code, double ThicknessMm)? ThresholdFinish,
        bool UseRoomLabels);

    /// <summary>The import category of a floor kind.</summary>
    /// <param name="kind">Slab or finish.</param>
    public static ImportCategory CategoryOf(FloorLayerKind kind) =>
        kind == FloorLayerKind.Slab ? ImportCategories.Slabs : ImportCategories.FloorFinishes;

    /// <summary>The floors of a drawing, read once per drawing.</summary>
    private FloorReadResult Read(AnalyzedDrawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        if (_read is null || !ReferenceEquals(_readDrawing, drawing))
        {
            _read = _reader.Read(drawing.Plan);
            _readDrawing = drawing;
        }

        return _read;
    }

    /// <summary>The summary section of the slab steps: each step, how far it drops, what gave the drop and its area.</summary>
    private static IEnumerable<ImportReportSection> StepSection(IReadOnlyList<SlabStepPlan> steps, bool slabs)
    {
        if (steps.Count == 0 || !slabs)
            yield break;

        yield return new ImportReportSection("Slab steps", steps.Count, steps.Select(s =>
            $"{s.Step.Id} in slab {s.Parent.Id} ({s.Step.SourceLayer}): {Math.Abs(s.DropMm) / 10.0:0.#} cm " +
            $"{(s.DropMm < 0 ? "lower" : "higher")} ({s.Source}), {s.Step.Boundary.Area / 1e6:0.00} m².").ToList(),
            ImportReportSeverity.Info);
    }

    /// <summary>The errors and warnings as summary sections, grouped by issue code with up to five drawing locations each.</summary>
    private static IReadOnlyList<ImportReportSection> IssueSections(IReadOnlyList<FloorIssue> issues)
    {
        var sections = new List<ImportReportSection>();
        AddSection(sections, "Floor outlines not imported", issues.Where(i => i.Severity == FloorIssueSeverity.Error).ToList(), ImportReportSeverity.Error);
        AddSection(sections, "Floor warnings", issues.Where(i => i.Severity == FloorIssueSeverity.Warning).ToList(), ImportReportSeverity.Warning);
        return sections;
    }

    private static void AddSection(List<ImportReportSection> sections, string title, IReadOnlyList<FloorIssue> issues, ImportReportSeverity severity)
    {
        if (issues.Count == 0)
            return;

        List<string> lines = issues.GroupBy(i => i.Code).Take(MaxListedIssueGroups).Select(group =>
        {
            string where = string.Join(", ", group.Take(5).Select(i => $"({i.LocationMm.X:F0}, {i.LocationMm.Y:F0})"));
            string more = group.Count() > 5 ? $", +{group.Count() - 5} more" : string.Empty;
            return $"{group.Key} at {where}{more}: {group.First().Message}";
        }).ToList();

        sections.Add(new ImportReportSection(title, issues.Count, lines, severity));
    }
}
