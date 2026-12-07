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
    private readonly RoomFinishCreator _roomFinishes;
    private readonly FloorZoneCreator _zones;
    private readonly RaisedFloorCreator _raised;
    private readonly FloorSlopeCreator _slopes;
    private readonly FloorRampCreator _ramps;
    private readonly ThresholdCreator _thresholds;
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
        _roomFinishes = new RoomFinishCreator(_service, rooms);
        _zones = new FloorZoneCreator(_service);
        _raised = new RaisedFloorCreator(_service);
        _slopes = new FloorSlopeCreator(_service);
        _ramps = new FloorRampCreator(_service);
        _thresholds = new ThresholdCreator(_service);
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
        _sections = FloorReportSections.StepSection(interpretation.SlabSteps, slabs)
            .Concat(FloorReportSections.IssueSections(interpretation.Issues))
            .ToList();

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
                ? _roomFinishes.Create(_roomWork, placement, zones, results, sections)
                : (Array.Empty<RoomFinishAssignment>(), Array.Empty<RoomFinishAssignment>());
            _zones.Create(_roomWork, zones, placement, rooms, results, sections);
            _raised.Create(_roomWork, placement, rooms, results, sections);
            _slopes.Create(_roomWork, placement, rooms, results, sections);
            _ramps.Create(_roomWork, placement, rooms, results, sections);
            if (labels > 0 && !_roomWork.UseRoomLabels)
            {
                sections.Add(new ImportReportSection("Room finishes", 0,
                    new[] { $"{labels} room label(s) were not used: room finishes are switched off in the settings." }, ImportReportSeverity.Warning));
            }

            _thresholds.Create(_roomWork, rooms, results, sections);
            FloorReportSections.ReportLevels(_roomWork, rooms.Concat(parts).ToList(), sections);
        }

        return new ImportModuleResult(Name, NoteTitle, _included,
            results.Select(r => new ImportEntry(r.RequestId, r.Success, r.HostElementId, r.Message)).ToList(),
            sections);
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
}
