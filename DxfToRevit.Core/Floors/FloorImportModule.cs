using DxfToRevit.Core.Dxf;
using DxfToRevit.Core.Import;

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
/// </remarks>
public sealed class FloorImportModule : IImportModule
{
    /// <summary>Most issue groups listed per summary section.</summary>
    public const int MaxListedIssueGroups = 8;

    private readonly BuildingModelService _service;
    private readonly DxfFloorReader _reader;
    private DxfDrawing? _readDrawing;
    private DxfFloorReadResult? _read;
    private IReadOnlyList<FloorCreationRequest> _toCreate = Array.Empty<FloorCreationRequest>();
    private IReadOnlyList<ImportReportSection> _sections = Array.Empty<ImportReportSection>();
    private bool _included;

    /// <summary>Creates the module.</summary>
    /// <param name="service">Validates the requests and calls the host creators.</param>
    /// <param name="reader">Reads the floor layers; the standard layer names when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="service"/> is <c>null</c>.</exception>
    public FloorImportModule(BuildingModelService service, DxfFloorReader? reader = null)
    {
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _reader = reader ?? new DxfFloorReader();
    }

    /// <inheritdoc />
    public string Name => "Floors";

    /// <inheritdoc />
    public string NoteTitle => "Floor notes";

    /// <inheritdoc />
    public IReadOnlyList<ImportCategory> Categories { get; } =
        new[] { ImportCategories.Slabs, ImportCategories.FloorFinishes };

    /// <inheritdoc />
    public int Order => 150;

    /// <inheritdoc />
    public bool RegenerateAfter => false;

    /// <inheritdoc />
    public int CountInDrawing(ImportCategory category, DxfDrawing drawing)
    {
        DxfFloorReadResult read = Read(drawing);
        return category == ImportCategories.Slabs ? read.Slabs.Count
            : category == ImportCategories.FloorFinishes ? read.Finishes.Count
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
        if (!_included)
            return ImportModulePlan.Nothing;

        FloorImportOptions options = context.Options.GetOrDefault(new FloorImportOptions());
        var interpreter = new FloorInterpreter(new FloorBuildUpCalculator(options.BuildUpDepthMm, options.MinScreedMm));
        FloorInterpretation interpretation = interpreter.Interpret(
            Read(context.Drawing), context.Drawing.Analysis.WallSolids.Select(w => w.Outline));
        _sections = IssueSections(interpretation.Issues);

        List<FloorCreationRequest> requests = new FloorCreationRequestFactory(context.Session, options)
            .FromInterpretation(interpretation)
            .Where(r => r.Kind == FloorLayerKind.Slab ? slabs : finishes)
            .ToList();

        if (!context.SkipExisting)
        {
            _toCreate = requests;
            return new ImportModulePlan(requests.Count, new Dictionary<ImportCategory, int>());
        }

        ExistingSplit<FloorCreationRequest> split =
            ExistingElementMatcher.Split(requests, r => r.Id, context.Existing.FindFloor);
        _toCreate = split.New;
        Dictionary<ImportCategory, int> skipped = requests
            .Where(r => split.Existing.ContainsKey(r.Id))
            .GroupBy(r => CategoryOf(r.Kind))
            .ToDictionary(g => g.Key, g => g.Count());
        return new ImportModulePlan(_toCreate.Count, skipped);
    }

    /// <inheritdoc />
    public ImportModuleResult Create(ImportBag shared)
    {
        IReadOnlyList<FloorCreationResult> results = _service.CreateFloors(_toCreate);
        return new ImportModuleResult(Name, NoteTitle, _included,
            results.Select(r => new ImportEntry(r.RequestId, r.Success, r.HostElementId, r.Message)).ToList(),
            _sections);
    }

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
