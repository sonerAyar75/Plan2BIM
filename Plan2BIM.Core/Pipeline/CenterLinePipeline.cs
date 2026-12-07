using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Layers;
using Plan2BIM.Core.Openings;
using Plan2BIM.Core.Walls;
using Plan2BIM.Core.Drawings;

namespace Plan2BIM.Core.Pipeline;

/// <summary>
/// End-to-end drawing workflow: wall lines → face pairs → centre lines → junctions → collinear merge
/// → closed wall footprints, plus columns and openings.
/// </summary>
/// <remarks>
/// <para>Stages, in order:</para>
/// <list type="number">
/// <item><description>Read the drawing once (<see cref="DrawingReader"/>), place it, read the user's layers as Plan2BIM layers, and classify its lines by layer (<see cref="LineImportService"/>).</description></item>
/// <item><description>Find parallel face pairs at wall-thickness distance (<see cref="WallFacePairFinder"/>).</description></item>
/// <item><description>Build wall models with centre lines between the overlapping faces (<see cref="WallModelManager"/>).</description></item>
/// <item><description>Bridge centre line gaps that are open on one side only (<see cref="OpenSideCenterLineBridger"/>).</description></item>
/// <item><description>Extend centre lines to form L and T junctions (<see cref="WallCenterLineJunctionProcessor"/>).</description></item>
/// <item><description>Merge collinear pieces of equal thickness (<see cref="CollinearCenterLineMerger"/>).</description></item>
/// <item><description>Offset each centre line into a closed footprint (<see cref="WallFootprintBuilder"/>).</description></item>
/// <item><description>Read columns from COLUMN* layers (<see cref="ColumnReader"/>).</description></item>
/// </list>
/// <para>Dependencies are injected through the primary constructor; the parameterless constructor uses default instances.</para>
/// </remarks>
public sealed class CenterLinePipeline
{
    /// <summary>
    /// Thickness (mm) assigned to a centre line that cannot be matched to any wall model.
    /// </summary>
    public const double DefaultThicknessMm = 200.0;

    private readonly LineImportService _importService;
    private readonly WallFacePairFinder _pairFinder;
    private readonly WallModelManager _wallManager;
    private readonly OpenSideCenterLineBridger _bridger;
    private readonly WallCenterLineJunctionProcessor _junctionProcessor;
    private readonly CollinearCenterLineMerger _collinearMerger;
    private readonly WallFootprintBuilder _footprintBuilder;
    private readonly DrawingReader? _drawingReader;
    private readonly ColumnReader _columnReader;
    private readonly OpeningReader _openingReader;
    private readonly OpeningRegionFilter _openingRegionFilter;
    private readonly OpeningInterpreter _openingInterpreter;
    private readonly UnmarkedGapReporter _unmarkedGapReporter;
    private readonly WallLayerRule _wallLayerRule;
    private readonly LayerRules _layerRules;
    private readonly CurvedWallFinder _curvedWallFinder;
    private readonly PlanGeometryReader _curveReader = new();

    /// <summary>Summary and products of one pipeline run.</summary>
    public sealed class Result
    {
        /// <summary>Wall centre lines after the collinear merge (of the straight walls).</summary>
        public IReadOnlyList<LineSegment2D> CenterLines { get; init; } = Array.Empty<LineSegment2D>();

        /// <summary>Number of LINE entities read from the drawing.</summary>
        public int InputLineCount { get; init; }

        /// <summary>Number of lines on wall layers.</summary>
        public int WallLineCount { get; init; }

        /// <summary>Number of accepted wall face pairs.</summary>
        public int PairCount { get; init; }

        /// <summary>Number of ambiguity messages (rejected candidate pairs).</summary>
        public int AmbiguityCount { get; init; }

        /// <summary>Number of centre lines after junction processing, before the collinear merge.</summary>
        public int CenterLineCountBeforeMerge { get; init; }

        /// <summary>Number of centre lines after the collinear merge.</summary>
        public int CenterLineCountAfterMerge { get; init; }

        /// <summary>Number of closed wall footprints.</summary>
        public int WallSolidCount { get; init; }

        /// <summary>Number of columns read from COLUMN* layers.</summary>
        public int ColumnCount { get; init; }

        /// <summary>Ambiguity messages from the face pair search.</summary>
        public IReadOnlyList<string> Ambiguities { get; init; } = Array.Empty<string>();

        /// <summary>Wall footprints (centre line + thickness) to create in the host.</summary>
        public IReadOnlyList<WallSolid2D> WallSolids { get; init; } = Array.Empty<WallSolid2D>();

        /// <summary>Columns read from the drawing.</summary>
        public IReadOnlyList<ColumnModel> Columns { get; init; } = Array.Empty<ColumnModel>();

        /// <summary>Number of opening markers found in the drawing.</summary>
        public int OpeningMarkerCount { get; init; }

        /// <summary>Openings attached to the wall footprints (hosted by <see cref="WallSolids"/>).</summary>
        public IReadOnlyList<OpeningModel> Openings { get; init; } = Array.Empty<OpeningModel>();

        /// <summary>Opening errors (not created) and warnings, including unmarked wall gaps.</summary>
        public IReadOnlyList<OpeningIssue> OpeningIssues { get; init; } = Array.Empty<OpeningIssue>();

        /// <summary>Number of curved walls (arc pairs on the wall layers; a full circle counts twice).</summary>
        public int CurvedWallCount { get; init; }

        /// <summary>Arcs and circles on wall layers left without a pair, as messages; they make no wall.</summary>
        public IReadOnlyList<string> UnpairedArcs { get; init; } = Array.Empty<string>();

        /// <summary>The entity types the drawing held that the readers do not use (hatches, dimensions, ...), with their counts.</summary>
        public IReadOnlyDictionary<string, int> SkippedEntities { get; init; } = new Dictionary<string, int>();

        /// <summary>The layers of the drawing read as Plan2BIM layers by the layer map (<see cref="LayerRules.Map"/>).</summary>
        public IReadOnlyList<LayerMapping> MappedLayers { get; init; } = Array.Empty<LayerMapping>();

        /// <summary>
        /// Entities per layer of the drawing, under the names of the drawing (before the layer map),
        /// without the door, window and opening blocks; <see cref="LayerReport"/> tells which are read.
        /// </summary>
        public IReadOnlyList<LayerCount> LayerContents { get; init; } = Array.Empty<LayerCount>();

        /// <summary>The unit the drawing was read in and where it came from; the drawing was scaled to millimetres by it.</summary>
        public DrawingUnitResolution Units { get; init; } = DrawingUnitResolution.AssumedMillimetres;
    }

    /// <summary>
    /// The unit the user chose for the drawing; <c>null</c> to decide it from the drawing
    /// (<see cref="DrawingUnitResolver"/>).
    /// </summary>
    public DrawingUnit? Unit { get; init; }

    /// <summary>Creates the pipeline with default collaborators (when there is no composition root).</summary>
    public CenterLinePipeline()
        : this(OpeningDefinitionRegistry.CreateDefault())
    {
    }

    /// <summary>
    /// Creates the pipeline with default collaborators, the given opening kinds (for example with
    /// default heights chosen by the user) and layer rules.
    /// </summary>
    /// <param name="openingDefinitions">Opening kinds recognised in the drawing.</param>
    /// <param name="layerRules">Wall and column layer rules; <see cref="LayerRules.Default"/> when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="openingDefinitions"/> is <c>null</c>.</exception>
    public CenterLinePipeline(OpeningDefinitionRegistry openingDefinitions, LayerRules? layerRules = null)
        : this(
            new LineImportService(
                null,
                new PlanGeometryReader(),
                new LineClassificationService(new LineClassifier((layerRules ?? LayerRules.Default).Walls))),
            new WallFacePairFinder(),
            new WallModelManager((layerRules ?? LayerRules.Default).Walls),
            new OpenSideCenterLineBridger(),
            new WallCenterLineJunctionProcessor(),
            new CollinearCenterLineMerger(maxGapMm: 5.0),
            new WallFootprintBuilder(),
            null,
            new ColumnReader((layerRules ?? LayerRules.Default).Columns),
            new OpeningReader(openingDefinitions ?? throw new ArgumentNullException(nameof(openingDefinitions))),
            wallLayerRule: (layerRules ?? LayerRules.Default).Walls,
            layerRules: layerRules)
    {
    }

    /// <summary>Primary constructor for dependency injection and tests.</summary>
    /// <param name="importService">Classifies drawing lines.</param>
    /// <param name="pairFinder">Finds wall face pairs.</param>
    /// <param name="wallManager">Builds wall models from pairs.</param>
    /// <param name="bridger">Bridges one-side-open gaps.</param>
    /// <param name="junctionProcessor">Forms L/T junctions.</param>
    /// <param name="collinearMerger">Merges collinear pieces.</param>
    /// <param name="footprintBuilder">Builds closed footprints.</param>
    /// <param name="drawingReader">Reads drawing files; <see cref="DrawingReader.Default"/> when <c>null</c>.</param>
    /// <param name="columnReader">Reads columns.</param>
    /// <param name="openingReader">Reads opening markers; default kinds when <c>null</c>.</param>
    /// <param name="openingRegionFilter">Removes jamb lines inside markers; default when <c>null</c>.</param>
    /// <param name="openingInterpreter">Attaches markers to walls; default when <c>null</c>.</param>
    /// <param name="unmarkedGapReporter">Reports unmarked wall gaps; default when <c>null</c>.</param>
    /// <param name="wallLayerRule">Wall layer rule for the arcs, circles and polylines of the wall layers; the default rule when <c>null</c>.</param>
    /// <param name="layerRules">All layer rules, with the layer map applied before the readers; the default rules (with <paramref name="wallLayerRule"/>) when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException">A required collaborator is <c>null</c>.</exception>
    public CenterLinePipeline(
        LineImportService importService,
        WallFacePairFinder pairFinder,
        WallModelManager wallManager,
        OpenSideCenterLineBridger bridger,
        WallCenterLineJunctionProcessor junctionProcessor,
        CollinearCenterLineMerger collinearMerger,
        WallFootprintBuilder footprintBuilder,
        DrawingReader? drawingReader,
        ColumnReader columnReader,
        OpeningReader? openingReader = null,
        OpeningRegionFilter? openingRegionFilter = null,
        OpeningInterpreter? openingInterpreter = null,
        UnmarkedGapReporter? unmarkedGapReporter = null,
        WallLayerRule? wallLayerRule = null,
        LayerRules? layerRules = null)
    {
        _layerRules = layerRules ?? (wallLayerRule is null ? LayerRules.Default : LayerRules.Default with { Walls = wallLayerRule });
        _openingReader = openingReader ?? new OpeningReader();
        _openingRegionFilter = openingRegionFilter ?? new OpeningRegionFilter();
        _openingInterpreter = openingInterpreter ?? new OpeningInterpreter();
        _unmarkedGapReporter = unmarkedGapReporter ?? new UnmarkedGapReporter();
        _wallLayerRule = wallLayerRule ?? LayerRules.Default.Walls;
        _curvedWallFinder = new CurvedWallFinder(_wallLayerRule);
        _importService = importService ?? throw new ArgumentNullException(nameof(importService));
        _pairFinder = pairFinder ?? throw new ArgumentNullException(nameof(pairFinder));
        _wallManager = wallManager ?? throw new ArgumentNullException(nameof(wallManager));
        _bridger = bridger ?? throw new ArgumentNullException(nameof(bridger));
        _junctionProcessor = junctionProcessor ?? throw new ArgumentNullException(nameof(junctionProcessor));
        _collinearMerger = collinearMerger ?? throw new ArgumentNullException(nameof(collinearMerger));
        _footprintBuilder = footprintBuilder ?? throw new ArgumentNullException(nameof(footprintBuilder));
        _drawingReader = drawingReader;
        _columnReader = columnReader ?? throw new ArgumentNullException(nameof(columnReader));
    }

    /// <summary>
    /// Analyses a drawing file (wall footprints, columns and openings) without writing anything.
    /// </summary>
    /// <param name="inputPath">Path of the drawing file.</param>
    /// <returns>The pipeline result.</returns>
    /// <exception cref="ArgumentException">The path is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file could not be read.</exception>
    public Result Analyze(string inputPath) => AnalyzeDrawing(inputPath).Analysis;

    /// <summary>
    /// Analyses a drawing file like <see cref="Analyze"/> and keeps the drawing with the result, so
    /// import modules can read entities the analysis does not cover (for example floor outlines).
    /// </summary>
    /// <param name="inputPath">Path of the drawing file.</param>
    /// <returns>The drawing and its analysis.</returns>
    /// <exception cref="ArgumentException">The path is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file could not be read.</exception>
    public AnalyzedDrawing AnalyzeDrawing(string inputPath) => AnalyzeDrawing(inputPath, PlanTransform.Identity);

    /// <summary>
    /// Analyses the drawing placed where it sits in the model (a linked DWG that was moved or
    /// rotated): the entities are moved before they are read (<see cref="PlanDrawing.Place"/>), so
    /// the result and the drawing are in model millimetres.
    /// </summary>
    /// <param name="inputPath">Path of the drawing file.</param>
    /// <param name="placement">Placement of the drawing in the model.</param>
    /// <returns>The placed drawing and its analysis.</returns>
    /// <exception cref="ArgumentException">The path is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file could not be read.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="placement"/> is <c>null</c>.</exception>
    public AnalyzedDrawing AnalyzeDrawing(string inputPath, PlanTransform placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        if (string.IsNullOrWhiteSpace(inputPath))
            throw new ArgumentException("Input path is required.", nameof(inputPath));

        PlanDrawing drawing = (_drawingReader ?? DrawingReader.Default).Read(inputPath);
        return AnalyzeDrawing(inputPath, drawing, placement);
    }

    /// <summary>
    /// Analyses a drawing that was already read: scaled to millimetres in the unit decided by
    /// <see cref="DrawingUnitResolver"/> (or <see cref="Unit"/>), then placed where it sits in the model.
    /// </summary>
    /// <param name="path">Path of the file the drawing was read from, kept with the result.</param>
    /// <param name="drawing">The drawing as read, in its own units.</param>
    /// <param name="placement">Placement of the drawing in the model, in millimetres; none when <c>null</c>.</param>
    /// <returns>The placed drawing in millimetres (layers mapped) and its analysis.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> or <paramref name="drawing"/> is <c>null</c>.</exception>
    public AnalyzedDrawing AnalyzeDrawing(string path, PlanDrawing drawing, PlanTransform? placement = null)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(drawing);

        // The wall layers tell the unit, also under the user's own layer names.
        PlanDrawing mapped = DrawingLayerMapping.Apply(drawing, _layerRules.Map, _layerRules.IsRead, out _);
        DrawingUnitResolution units = new DrawingUnitResolver(_wallLayerRule).Resolve(mapped, Unit);

        PlanDrawing placed = drawing.InMillimetres(units.Unit).Place(placement ?? PlanTransform.Identity);
        (PlanDrawing analysed, Result result) = Execute(placed, units);
        return new AnalyzedDrawing(path, analysed, result);
    }

    /// <summary>Shared implementation of the analysis; returns the drawing with its layers mapped, and the result.</summary>
    private (PlanDrawing Drawing, Result Result) Execute(PlanDrawing placed, DrawingUnitResolution units)
    {
        // What each layer of the drawing holds, under its own name; then the user's layers are
        // read as Plan2BIM layers.
        List<(string Handle, string Layer)> sourceLayers = placed.Entities.Select(e => (e.Handle, e.Layer)).ToList();
        PlanDrawing document = DrawingLayerMapping.Apply(placed, _layerRules.Map, _layerRules.IsRead, out IReadOnlyList<LayerMapping> mappedLayers);

        // Lines, and on the wall layers the straight segments of polylines; arcs and circles there are curved walls.
        (IReadOnlyList<PlanLineModel> polylineLines, IReadOnlyList<PlanArcModel> arcs) = _curveReader.ReadCurves(document, _wallLayerRule.IsWallLayer);
        IReadOnlyList<ClassifiedLine> classifiedLines = _importService.Import(document)
            .Concat(new LineClassificationService(new LineClassifier(_wallLayerRule)).Classify(polylineLines))
            .ToList();
        IReadOnlyList<CurvedWall> curvedWalls = _curvedWallFinder.Find(arcs, out IReadOnlyList<string> unpairedArcs);
        int wallCount = classifiedLines.Count(l => l.IsWallLayer);

        // Opening markers: jamb lines inside them are ignored and the wall runs through them.
        OpeningReadResult markerResult = _openingReader.ReadMarkers(document);
        IReadOnlyList<OpeningMarker> markers = markerResult.Markers;
        IReadOnlyList<ClassifiedLine> wallInput =
            _openingRegionFilter.RemoveLinesInside(classifiedLines, markers, out _);

        WallFacePairFinderResult pairResult = _pairFinder.FindPairs(wallInput);

        var walls = new List<WallModel>();
        int index = 0;
        foreach (WallFacePair pair in pairResult.Pairs)
            walls.Add(_wallManager.CreateFromFacePair($"W{++index:D3}", pair));

        IReadOnlyList<ColumnModel> columns = _columnReader.ReadColumns(document);

        IReadOnlyList<LineSegment2D> bridgedCenterLines = _bridger.Bridge(
            walls, pairResult.Pairs, markers.Select(m => m.Outline).ToList(), out IReadOnlyList<LineSegment2D> openGaps);
        var thicknesses = AssignThicknesses(bridgedCenterLines, walls);

        // Junction processing keeps order and count, so the thickness list stays aligned.
        IReadOnlyList<LineSegment2D> afterJunction =
            _junctionProcessor.Process(bridgedCenterLines, thicknesses);

        // Thickness-aware merge: collinear walls of different thickness stay separate.
        IReadOnlyList<CollinearCenterLineMerger.MergedSegment> mergedWithThickness =
            _collinearMerger.Merge(afterJunction, thicknesses);

        var mergedThicknesses = mergedWithThickness.Select(m => m.ThicknessMm).ToList();

        // A wall running into a straight wall where that one turns into a curved wall ends at its face.
        var merged = CurvedJoinBranchTrimmer.Trim(
                mergedWithThickness.Select(m => m.Segment).ToList(),
                mergedThicknesses,
                curvedWalls.SelectMany(c => new[] { c.CenterArc.Start, c.CenterArc.End }).ToList(),
                out IReadOnlyList<Vector2> unjoined)
            .ToList();
        IReadOnlyList<WallSolid2D> straightSolids = _footprintBuilder.BuildMany(merged, mergedThicknesses)
            .Select(s => unjoined.Count == 0 ? s : new WallSolid2D(s.CenterLine, s.ThicknessMm, s.Outline)
            {
                UnjoinedStart = unjoined.Any(p => Vector2.Distance(p, s.CenterLine.Start) <= GeometryTolerance.PointDistanceMm),
                UnjoinedEnd = unjoined.Any(p => Vector2.Distance(p, s.CenterLine.End) <= GeometryTolerance.PointDistanceMm)
            })
            .ToList();
        IReadOnlyList<WallSolid2D> wallSolids = straightSolids
            .Concat(curvedWalls.Select(c => WallSolid2D.FromArc(c.CenterArc, c.ThicknessMm)))
            .ToList();

        // Doors and windows are matched to straight walls only (curved walls take openings in a later step).
        OpeningInterpretation openings = _openingInterpreter.Interpret(markers, straightSolids);

        // A gap where a straight wall turns into a curved one is no opening.
        openGaps = openGaps.Where(g => !curvedWalls.Any(c => TouchesEnd(g, c))).ToList();
        var openingIssues = markerResult.Issues
            .Concat(openings.Issues)
            .Concat(_unmarkedGapReporter.Report(openGaps, walls, columns))
            .ToList();

        return (document, new Result
        {
            CenterLines = merged,
            InputLineCount = classifiedLines.Count,
            WallLineCount = wallCount,
            PairCount = pairResult.Pairs.Count,
            AmbiguityCount = pairResult.Ambiguities.Count,
            CenterLineCountBeforeMerge = afterJunction.Count,
            CenterLineCountAfterMerge = merged.Count,
            WallSolidCount = wallSolids.Count,
            ColumnCount = columns.Count,
            Ambiguities = pairResult.Ambiguities.ToList(),
            WallSolids = wallSolids,
            Columns = columns,
            OpeningMarkerCount = markers.Count,
            Openings = openings.Openings,
            OpeningIssues = openingIssues,
            CurvedWallCount = curvedWalls.Count,
            UnpairedArcs = unpairedArcs,
            SkippedEntities = document.SkippedEntities,
            MappedLayers = mappedLayers,
            LayerContents = CountByLayer(sourceLayers, markers),
            Units = units
        });
    }

    /// <summary>
    /// Entities per layer of the drawing, under the layer names of the drawing, leaving out the
    /// door, window and opening blocks (they are read by block name on any layer).
    /// </summary>
    private static IReadOnlyList<LayerCount> CountByLayer(IEnumerable<(string Handle, string Layer)> entities, IReadOnlyList<OpeningMarker> markers)
    {
        var markerHandles = markers.Select(m => m.Handle).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return entities
            .Where(e => !markerHandles.Contains(e.Handle))
            .GroupBy(e => e.Layer, StringComparer.OrdinalIgnoreCase)
            .Select(g => new LayerCount(g.Key, g.Count()))
            .OrderBy(c => c.Layer, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>Whether a gap between straight walls ends where a curved wall ends (within its thickness).</summary>
    private static bool TouchesEnd(LineSegment2D gap, CurvedWall wall)
    {
        double reach = wall.ThicknessMm + GeometryTolerance.PointDistanceMm;
        return new[] { wall.CenterArc.Start, wall.CenterArc.End }
            .Any(e => Vector2.Distance(e, gap.Start) <= reach || Vector2.Distance(e, gap.End) <= reach);
    }

    /// <summary>
    /// Assigns a thickness to every centre line by finding the closest parallel wall centre line
    /// (within 1 mm) that overlaps it. Ties prefer the thicker wall; centre lines without a match
    /// get <see cref="DefaultThicknessMm"/>.
    /// </summary>
    private static IReadOnlyList<double> AssignThicknesses(
        IReadOnlyList<LineSegment2D> centerLines,
        IReadOnlyList<WallModel> walls)
    {
        var result = new double[centerLines.Count];
        for (int i = 0; i < centerLines.Count; i++)
        {
            LineSegment2D cl = centerLines[i];
            double best = 0;
            double bestDist = double.MaxValue;

            foreach (WallModel wall in walls)
            {
                if (wall.CenterLine is null)
                    continue;
                if (!cl.IsParallelTo(wall.CenterLine))
                    continue;
                double d = cl.GetDistanceToParallelLine(wall.CenterLine);
                if (d > GeometryTolerance.PointDistanceMm)
                    continue;
                if (!cl.OverlapsAlongLength(wall.CenterLine) &&
                    !wall.CenterLine.OverlapsAlongLength(cl))
                    continue;

                if (d < bestDist)
                {
                    bestDist = d;
                    best = wall.ThicknessMm;
                }
                else if (Math.Abs(d - bestDist) < 1e-6)
                    best = Math.Max(best, wall.ThicknessMm);
            }

            result[i] = best > 0 ? best : DefaultThicknessMm;
        }

        return result;
    }
}
