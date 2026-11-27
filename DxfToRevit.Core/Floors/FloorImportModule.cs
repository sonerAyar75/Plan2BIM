using DxfToRevit.Core.Dxf;
using DxfToRevit.Core.Import;
using netDxf;

namespace DxfToRevit.Core.Floors;

/// <summary>
/// Structural slabs and floor finishes from the closed outlines of the floor layers
/// (<c>FLOOR-STRUCTURAL-&lt;cm&gt;</c>, <c>FLOOR-FINISH-&lt;code&gt;-&lt;cm&gt;</c>). The slab top is at
/// the level; screed and finish are one floor whose top is the finished floor, level + build-up. Reports the
/// outlines that could not be used and the warnings of the checks.
/// </summary>
/// <remarks>
/// The floors are read from <see cref="DxfDrawing.Document"/> with <see cref="DxfFloorReader"/>, so
/// the wall analysis does not change. The heights come from <see cref="FloorImportOptions"/>.
/// Room labels (texts on finish layers) give whole rooms of the host model their finish, through
/// <see cref="IRoomHost"/>, once the walls are in the model (see <see cref="Create"/>).
/// </remarks>
public sealed class FloorImportModule : IImportModule
{
    /// <summary>Most issue groups listed per summary section.</summary>
    public const int MaxListedIssueGroups = 8;

    private readonly BuildingModelService _service;
    private readonly DxfFloorReader _reader;
    private readonly IRoomHost? _rooms;
    private DxfDrawing? _readDrawing;
    private DxfFloorReadResult? _read;
    private IReadOnlyList<FloorCreationRequest> _toCreate = Array.Empty<FloorCreationRequest>();
    private IReadOnlyList<ImportReportSection> _sections = Array.Empty<ImportReportSection>();
    private bool _included;
    private RoomFinishWork? _roomWork;

    /// <summary>Creates the module.</summary>
    /// <param name="service">Validates the requests and calls the host creators.</param>
    /// <param name="reader">Reads the floor layers; the standard layer names when <c>null</c>.</param>
    /// <param name="rooms">Rooms of the host model, for room labels; without it labels are not used.</param>
    /// <exception cref="ArgumentNullException"><paramref name="service"/> is <c>null</c>.</exception>
    public FloorImportModule(BuildingModelService service, DxfFloorReader? reader = null, IRoomHost? rooms = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _reader = reader ?? new DxfFloorReader();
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
    public int CountInDrawing(ImportCategory category, DxfDrawing drawing)
    {
        DxfFloorReadResult read = Read(drawing);
        return category == ImportCategories.Slabs ? read.Slabs.Count
            : category == ImportCategories.FloorFinishes ? read.Finishes.Count + read.Labels.Count
            : 0;
    }

    /// <summary>The finish codes of a drawing (drawn outlines and room labels), sorted, for the finish type map.</summary>
    /// <param name="drawing">The DXF drawing.</param>
    /// <param name="reader">Reads the floor layers; the standard layer names when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="drawing"/> is <c>null</c>.</exception>
    public static IReadOnlyList<string> FinishCodes(DxfDrawing drawing, DxfFloorReader? reader = null)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        DxfFloorReadResult read = (reader ?? new DxfFloorReader()).Read(drawing.Document);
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
        DxfFloorReadResult read = Read(context.Drawing);
        FloorInterpretation interpretation = interpreter.Interpret(
            read, context.Drawing.Analysis.WallSolids.Select(w => w.Outline));
        _sections = IssueSections(interpretation.Issues);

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
                interpretation, read.Finishes, factory, context.Session.BaseLevelName,
                context.SkipExisting ? context.Existing : null, doorways,
                new FloorBuildUpCalculator(options.BuildUpDepthMm, options.MinScreedMm),
                string.IsNullOrWhiteSpace(options.ThresholdCode)
                    ? null
                    : (options.ThresholdCode.Trim().ToUpperInvariant(), options.ThresholdThicknessMm),
                options.UseRoomLabels);
            later = (options.UseRoomLabels ? interpretation.RoomFinishes.Count : 0) + doorways.Count;
        }

        if (!context.SkipExisting)
        {
            _toCreate = requests;
            return new ImportModulePlan(requests.Count + later, new Dictionary<ImportCategory, int>());
        }

        ExistingSplit<FloorCreationRequest> split =
            ExistingElementMatcher.Split(requests, r => r.Id, context.Existing.FindFloor);
        _toCreate = split.New;
        Dictionary<ImportCategory, int> skipped = requests
            .Where(r => split.Existing.ContainsKey(r.Id))
            .GroupBy(r => CategoryOf(r.Kind))
            .ToDictionary(g => g.Key, g => g.Count());
        return new ImportModulePlan(_toCreate.Count + later, skipped);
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
        var results = new List<FloorCreationResult>(_service.CreateFloors(_toCreate));
        var sections = new List<ImportReportSection>(_sections);
        if (_roomWork is not null)
        {
            int labels = _roomWork.Interpretation.RoomFinishes.Count;
            IReadOnlyList<RoomFinishAssignment> rooms = labels > 0 && _roomWork.UseRoomLabels
                ? CreateRoomFinishes(_roomWork, results, sections)
                : Array.Empty<RoomFinishAssignment>();
            if (labels > 0 && !_roomWork.UseRoomLabels)
            {
                sections.Add(new ImportReportSection("Room finishes", 0,
                    new[] { $"{labels} room label(s) were not used: room finishes are switched off in the settings." }, IsError: false));
            }

            CreateThresholds(_roomWork, rooms, results, sections);
            ReportLevels(_roomWork, rooms, sections);
        }

        return new ImportModuleResult(Name, NoteTitle, _included,
            results.Select(r => new ImportEntry(r.RequestId, r.Success, r.HostElementId, r.Message)).ToList(),
            sections);
    }

    /// <summary>
    /// Places the rooms, matches the labels and creates the finish floors of the rooms; returns the
    /// rooms that have a finish now.
    /// </summary>
    private IReadOnlyList<RoomFinishAssignment> CreateRoomFinishes(
        RoomFinishWork work, List<FloorCreationResult> results, List<ImportReportSection> sections)
    {
        if (_rooms is null)
        {
            sections.Add(new ImportReportSection("Room finishes", work.Interpretation.RoomFinishes.Count,
                new[] { "Rooms are not available here; the room labels were not used." }, IsError: true));
            return Array.Empty<RoomFinishAssignment>();
        }

        RoomPlacement placement = _rooms.PlaceRooms(work.LevelName, work.Interpretation.Separations);
        RoomFinishMatch found = new RoomFinishMatcher().Match(
            placement.Rooms, work.Interpretation.RoomFinishes, work.DrawnFinishes);
        var levelIssues = new List<FloorIssue>();
        RoomFinishMatch match = found with { Assignments = ApplyLevels(work, found.Assignments, levelIssues) };

        IReadOnlyList<FloorCreationRequest> requests = work.Factory.FromRooms(match.Assignments);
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

        // Rooms whose finish is in the model are described; a room whose finish failed is left as it was.
        var notes = new List<string>(placement.Notes);
        foreach (RoomFinishAssignment assignment in match.Assignments)
        {
            if (!finished.Contains(FloorCreationRequestFactory.RoomFinishId(assignment.Room.Id)))
                continue;

            string? note = _rooms.DescribeRoom(assignment.Room.Id, new RoomDescription(
                assignment.RoomName, assignment.Finish.Label.Code));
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
        lines.AddRange(notes);
        sections.Add(new ImportReportSection("Room finishes", match.Assignments.Count, lines, IsError: false));
        sections.AddRange(IssueSections(match.Issues.Concat(levelIssues).ToList())
            .Select(s => s with { Title = "Room " + s.Title.ToLowerInvariant() }));
        return match.Assignments.Where(a => finished.Contains(FloorCreationRequestFactory.RoomFinishId(a.Room.Id))).ToList();
    }

    /// <summary>
    /// Raises or lowers the rooms by the level marks standing in them (marks in drawn finishes belong
    /// to those): the screed takes up the difference. A room lowered so far that its finish does not
    /// fit above the slab gets no finish.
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
            if (offset == 0)
            {
                result.Add(assignment);
                continue;
            }

            FloorBuildUp buildUp = work.BuildUp.ForFinish(label.FinishThicknessMm, offset);
            if (!buildUp.Fits)
            {
                issues.Add(FloorInterpreter.LoweredBelowSlab(name, label.Handle, label.PositionMm, buildUp));
                continue;
            }

            if (work.BuildUp.IsScreedTooThin(buildUp))
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.ScreedTooThin, label.Handle, label.PositionMm,
                    $"{name} is lowered by {-offset / 10.0:0.#} cm and leaves {buildUp.ScreedThicknessMm / 10.0:0.#} cm of screed, " +
                    $"less than {work.BuildUp.MinScreedMm / 10.0:0.#} cm."));
            }

            result.Add(assignment with { Finish = assignment.Finish with { BuildUp = buildUp } });
        }

        return result;
    }

    /// <summary>The level marks that do not stand in a drawn finish: those are for the rooms.</summary>
    private static List<LevelMark> RoomMarks(RoomFinishWork work) =>
        work.Interpretation.LevelMarks
            .Where(m => !work.DrawnFinishes.Any(f => f.Boundary.Contains(m.PositionMm, 1.0)))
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
        sections.Add(new ImportReportSection("Level marks", lines.Count - 1, lines, IsError: false));
        AddSection(sections, "Level mark warnings", unused.Select(m => FloorIssue.Warning(
            FloorIssueCode.LevelMarkOutsideFinishes, m.Handle, m.PositionMm,
            $"Level mark {m.Text} ({m.SourceLayer}) stands in no finish area and was not used.")).ToList(), isError: false);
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

            double offset = LevelAt(FinishAt(doorway.SwingPointMm) is not null ? doorway.SwingPointMm : doorway.OtherPointMm);
            FloorBuildUp buildUp = work.BuildUp.ForFinish(finish.Value.ThicknessMm, offset);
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
        sections.Add(new ImportReportSection("Thresholds", planned.Count, lines, IsError: false));
    }

    /// <summary>What <see cref="Plan"/> prepared for the room finishes and thresholds, used in <see cref="Create"/>.</summary>
    private sealed record RoomFinishWork(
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
    private DxfFloorReadResult Read(DxfDrawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        if (_read is null || !ReferenceEquals(_readDrawing, drawing))
        {
            _read = _reader.Read(drawing.Document);
            _readDrawing = drawing;
        }

        return _read;
    }

    /// <summary>The errors and warnings as summary sections, grouped by issue code with up to five DXF locations each.</summary>
    private static IReadOnlyList<ImportReportSection> IssueSections(IReadOnlyList<FloorIssue> issues)
    {
        var sections = new List<ImportReportSection>();
        AddSection(sections, "Floor outlines not imported", issues.Where(i => i.Severity == FloorIssueSeverity.Error).ToList(), isError: true);
        AddSection(sections, "Floor warnings", issues.Where(i => i.Severity == FloorIssueSeverity.Warning).ToList(), isError: false);
        return sections;
    }

    private static void AddSection(List<ImportReportSection> sections, string title, IReadOnlyList<FloorIssue> issues, bool isError)
    {
        if (issues.Count == 0)
            return;

        List<string> lines = issues.GroupBy(i => i.Code).Take(MaxListedIssueGroups).Select(group =>
        {
            string where = string.Join(", ", group.Take(5).Select(i => $"({i.LocationMm.X:F0}, {i.LocationMm.Y:F0})"));
            string more = group.Count() > 5 ? $", +{group.Count() - 5} more" : string.Empty;
            return $"{group.Key} at {where}{more}: {group.First().Message}";
        }).ToList();

        sections.Add(new ImportReportSection(title, issues.Count, lines, isError));
    }
}
