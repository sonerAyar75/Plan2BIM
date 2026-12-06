using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Layers;
using Plan2BIM.Core.Openings;
using Plan2BIM.Core.Walls;
using netDxf;

namespace Plan2BIM.Core.Dxf;

/// <summary>
/// End-to-end DXF workflow: wall lines → face pairs → centerlines → junctions → collinear merge
/// → closed wall footprints, plus column reading and an optional DXF simulation output.
/// </summary>
/// <remarks>
/// <para>Stages, in order:</para>
/// <list type="number">
/// <item><description>Load the DXF once (<see cref="DxfReader"/>) and classify its LINE entities by layer (<see cref="DxfLineImportService"/>).</description></item>
/// <item><description>Find parallel face pairs at wall-thickness distance (<see cref="WallFacePairFinder"/>).</description></item>
/// <item><description>Build wall models with centerlines between the overlapping faces (<see cref="WallModelManager"/>).</description></item>
/// <item><description>Bridge centerline gaps that are open on one side only (<see cref="OpenSideCenterLineBridger"/>).</description></item>
/// <item><description>Extend centerlines to form L and T junctions (<see cref="WallCenterLineJunctionProcessor"/>).</description></item>
/// <item><description>Merge collinear pieces of equal thickness (<see cref="CollinearCenterLineMerger"/>).</description></item>
/// <item><description>Offset each centerline into a closed footprint (<see cref="WallFootprintBuilder"/>).</description></item>
/// <item><description>Read columns from COLUMN* layers (<see cref="DxfColumnReader"/>).</description></item>
/// <item><description>Optionally write the simulation DXF (<see cref="DxfSimulationWriter"/>).</description></item>
/// </list>
/// <para>Dependencies are injected through the primary constructor; the parameterless constructor uses default instances.</para>
/// </remarks>
public sealed class DxfCenterLinePipeline
{
    /// <summary>
    /// Thickness (mm) assigned to a centerline that cannot be matched to any wall model.
    /// </summary>
    public const double DefaultThicknessMm = 200.0;

    private readonly DxfLineImportService _importService;
    private readonly WallFacePairFinder _pairFinder;
    private readonly WallModelManager _wallManager;
    private readonly OpenSideCenterLineBridger _bridger;
    private readonly WallCenterLineJunctionProcessor _junctionProcessor;
    private readonly CollinearCenterLineMerger _collinearMerger;
    private readonly WallFootprintBuilder _footprintBuilder;
    private readonly DxfReader _dxfReader;
    private readonly DxfColumnReader _columnReader;
    private readonly DxfSimulationWriter _simulationWriter;
    private readonly DxfOpeningReader _openingReader;
    private readonly OpeningRegionFilter _openingRegionFilter;
    private readonly OpeningInterpreter _openingInterpreter;
    private readonly UnmarkedGapReporter _unmarkedGapReporter;
    private readonly WallLayerRule _wallLayerRule;
    private readonly LayerRules _layerRules;
    private readonly CurvedWallFinder _curvedWallFinder;
    private readonly DxfGeometryReader _curveReader = new();

    /// <summary>Summary and products of one pipeline run.</summary>
    public sealed class Result
    {
        /// <summary>Path of the written simulation DXF; <c>null</c> when produced by <see cref="Analyze"/>.</summary>
        public string? OutputPath { get; init; }

        /// <summary>Number of LINE entities read from the DXF.</summary>
        public int InputLineCount { get; init; }

        /// <summary>Number of lines on wall layers.</summary>
        public int WallLineCount { get; init; }

        /// <summary>Number of accepted wall face pairs.</summary>
        public int PairCount { get; init; }

        /// <summary>Number of ambiguity messages (rejected candidate pairs).</summary>
        public int AmbiguityCount { get; init; }

        /// <summary>Number of centerlines after junction processing, before the collinear merge.</summary>
        public int CenterLineCountBeforeMerge { get; init; }

        /// <summary>Number of centerlines after the collinear merge.</summary>
        public int CenterLineCountAfterMerge { get; init; }

        /// <summary>Number of closed wall footprints.</summary>
        public int WallSolidCount { get; init; }

        /// <summary>Number of columns read from COLUMN* layers.</summary>
        public int ColumnCount { get; init; }

        /// <summary>Ambiguity messages from the face pair search.</summary>
        public IReadOnlyList<string> Ambiguities { get; init; } = Array.Empty<string>();

        /// <summary>Wall footprints (centerline + thickness) to create in the host.</summary>
        public IReadOnlyList<WallSolid2D> WallSolids { get; init; } = Array.Empty<WallSolid2D>();

        /// <summary>Columns read from the DXF.</summary>
        public IReadOnlyList<ColumnModel> Columns { get; init; } = Array.Empty<ColumnModel>();

        /// <summary>Number of opening markers found in the DXF.</summary>
        public int OpeningMarkerCount { get; init; }

        /// <summary>Openings attached to the wall footprints (hosted by <see cref="WallSolids"/>).</summary>
        public IReadOnlyList<OpeningModel> Openings { get; init; } = Array.Empty<OpeningModel>();

        /// <summary>Opening errors (not created) and warnings, including unmarked wall gaps.</summary>
        public IReadOnlyList<OpeningIssue> OpeningIssues { get; init; } = Array.Empty<OpeningIssue>();

        /// <summary>Number of curved walls (arc pairs on the wall layers; a full circle counts twice).</summary>
        public int CurvedWallCount { get; init; }

        /// <summary>Arcs and circles on wall layers left without a pair, as messages; they make no wall.</summary>
        public IReadOnlyList<string> UnpairedArcs { get; init; } = Array.Empty<string>();

        /// <summary>For a DWG: the entity types it held that the readers do not use, with their counts; empty for a DXF.</summary>
        public IReadOnlyDictionary<string, int> SkippedDwgEntities { get; init; } = new Dictionary<string, int>();

        /// <summary>The layers of the drawing read as Plan2BIM layers by the layer map (<see cref="LayerRules.Map"/>).</summary>
        public IReadOnlyList<LayerMapping> MappedLayers { get; init; } = Array.Empty<LayerMapping>();

        /// <summary>
        /// Entities per layer of the drawing, under the names of the drawing (before the layer map),
        /// without the door, window and opening blocks; <see cref="LayerReport"/> tells which are read.
        /// </summary>
        public IReadOnlyList<LayerCount> LayerContents { get; init; } = Array.Empty<LayerCount>();
    }

    /// <summary>Creates the pipeline with default collaborators (when there is no composition root).</summary>
    public DxfCenterLinePipeline()
        : this(OpeningDefinitionRegistry.CreateDefault())
    {
    }

    /// <summary>
    /// Creates the pipeline with default collaborators, the given opening kinds (for example with
    /// default heights chosen by the user) and layer rules.
    /// </summary>
    /// <param name="openingDefinitions">Opening kinds recognised in the DXF.</param>
    /// <param name="layerRules">Wall and column layer rules; <see cref="LayerRules.Default"/> when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="openingDefinitions"/> is <c>null</c>.</exception>
    public DxfCenterLinePipeline(OpeningDefinitionRegistry openingDefinitions, LayerRules? layerRules = null)
        : this(
            new DxfLineImportService(
                new DxfReader(),
                new DxfGeometryReader(),
                new DxfLineClassificationService(new DxfLineClassifier((layerRules ?? LayerRules.Default).Walls))),
            new WallFacePairFinder(),
            new WallModelManager((layerRules ?? LayerRules.Default).Walls),
            new OpenSideCenterLineBridger(),
            new WallCenterLineJunctionProcessor(),
            new CollinearCenterLineMerger(maxGapMm: 5.0),
            new WallFootprintBuilder(),
            new DxfReader(),
            new DxfColumnReader((layerRules ?? LayerRules.Default).Columns),
            new DxfSimulationWriter(),
            new DxfOpeningReader(openingDefinitions ?? throw new ArgumentNullException(nameof(openingDefinitions))),
            wallLayerRule: (layerRules ?? LayerRules.Default).Walls,
            layerRules: layerRules)
    {
    }

    /// <summary>Primary constructor for dependency injection and tests.</summary>
    /// <param name="importService">Classifies DXF lines.</param>
    /// <param name="pairFinder">Finds wall face pairs.</param>
    /// <param name="wallManager">Builds wall models from pairs.</param>
    /// <param name="bridger">Bridges one-side-open gaps.</param>
    /// <param name="junctionProcessor">Forms L/T junctions.</param>
    /// <param name="collinearMerger">Merges collinear pieces.</param>
    /// <param name="footprintBuilder">Builds closed footprints.</param>
    /// <param name="dxfReader">Loads the DXF file.</param>
    /// <param name="columnReader">Reads columns.</param>
    /// <param name="simulationWriter">Writes the simulation DXF.</param>
    /// <param name="openingReader">Reads opening markers; default kinds when <c>null</c>.</param>
    /// <param name="openingRegionFilter">Removes jamb lines inside markers; default when <c>null</c>.</param>
    /// <param name="openingInterpreter">Attaches markers to walls; default when <c>null</c>.</param>
    /// <param name="unmarkedGapReporter">Reports unmarked wall gaps; default when <c>null</c>.</param>
    /// <param name="wallLayerRule">Wall layer rule for the arcs, circles and polylines of the wall layers; the default rule when <c>null</c>.</param>
    /// <param name="layerRules">All layer rules, with the layer map applied before the readers; the default rules (with <paramref name="wallLayerRule"/>) when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException">A required collaborator is <c>null</c>.</exception>
    public DxfCenterLinePipeline(
        DxfLineImportService importService,
        WallFacePairFinder pairFinder,
        WallModelManager wallManager,
        OpenSideCenterLineBridger bridger,
        WallCenterLineJunctionProcessor junctionProcessor,
        CollinearCenterLineMerger collinearMerger,
        WallFootprintBuilder footprintBuilder,
        DxfReader dxfReader,
        DxfColumnReader columnReader,
        DxfSimulationWriter simulationWriter,
        DxfOpeningReader? openingReader = null,
        OpeningRegionFilter? openingRegionFilter = null,
        OpeningInterpreter? openingInterpreter = null,
        UnmarkedGapReporter? unmarkedGapReporter = null,
        WallLayerRule? wallLayerRule = null,
        LayerRules? layerRules = null)
    {
        _layerRules = layerRules ?? (wallLayerRule is null ? LayerRules.Default : LayerRules.Default with { Walls = wallLayerRule });
        _openingReader = openingReader ?? new DxfOpeningReader();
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
        _dxfReader = dxfReader ?? throw new ArgumentNullException(nameof(dxfReader));
        _columnReader = columnReader ?? throw new ArgumentNullException(nameof(columnReader));
        _simulationWriter = simulationWriter ?? throw new ArgumentNullException(nameof(simulationWriter));
    }

    /// <summary>
    /// Analyses the DXF (wall footprints and columns) without writing anything to disk.
    /// Use this from callers that must not have side effects, such as the Revit add-in.
    /// </summary>
    /// <param name="inputPath">Path of the DXF file.</param>
    /// <returns>The pipeline result; <see cref="Result.OutputPath"/> is <c>null</c>.</returns>
    /// <exception cref="ArgumentException">The path is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    public Result Analyze(string inputPath) => Execute(inputPath, outputPath: null, writeOutput: false).Result;

    /// <summary>
    /// Analyses the DXF like <see cref="Analyze"/> and keeps the loaded document with the result, so
    /// import modules can read entities the analysis does not cover (for example floor outlines).
    /// </summary>
    /// <param name="inputPath">Path of the DXF file.</param>
    /// <returns>The document and its analysis.</returns>
    /// <exception cref="ArgumentException">The path is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    public DxfDrawing AnalyzeDrawing(string inputPath) => AnalyzeDrawing(inputPath, PlanTransform.Identity);

    /// <summary>
    /// Analyses the drawing placed where it sits in the model (a linked DWG that was moved or
    /// rotated): the entities are moved before they are read (<see cref="DxfDocumentPlacement"/>), so
    /// the result and the document are in model millimetres.
    /// </summary>
    /// <param name="inputPath">Path of the DXF or DWG file.</param>
    /// <param name="placement">Placement of the drawing in the model.</param>
    /// <returns>The placed document and its analysis.</returns>
    /// <exception cref="ArgumentException">The path is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="placement"/> is <c>null</c>.</exception>
    public DxfDrawing AnalyzeDrawing(string inputPath, PlanTransform placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        (DxfDocument document, Result result) = Execute(inputPath, outputPath: null, writeOutput: false, placement);
        return new DxfDrawing(inputPath, document, result);
    }

    /// <summary>
    /// Runs the full pipeline and writes the simulation DXF. When <paramref name="outputPath"/> is
    /// omitted, <c>&lt;input&gt;_centerline.dxf</c> is written next to the input file.
    /// </summary>
    /// <param name="inputPath">Path of the DXF file.</param>
    /// <param name="outputPath">Optional output path.</param>
    /// <returns>The pipeline result, including the written output path.</returns>
    /// <exception cref="ArgumentException">The input path is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    public Result Run(string inputPath, string? outputPath = null) =>
        Execute(inputPath, outputPath, writeOutput: true).Result;

    /// <summary>Shared implementation of <see cref="Analyze"/>, <see cref="AnalyzeDrawing(string)"/> and <see cref="Run"/>; returns the loaded document with the result.</summary>
    private (DxfDocument Document, Result Result) Execute(string inputPath, string? outputPath, bool writeOutput, PlanTransform? placement = null)
    {
        if (string.IsNullOrWhiteSpace(inputPath))
            throw new ArgumentException("Input path is required.", nameof(inputPath));

        if (!File.Exists(inputPath))
            throw new FileNotFoundException("DXF file not found.", inputPath);

        if (writeOutput)
        {
            outputPath ??= Path.Combine(
                Path.GetDirectoryName(inputPath) ?? ".",
                Path.GetFileNameWithoutExtension(inputPath) + "_centerline.dxf");
        }

        // The DXF is loaded once; lines, columns and the simulation output share the same document.
        DxfDocument document = _dxfReader.Read(inputPath);
        DxfDocumentPlacement.Apply(document, placement ?? PlanTransform.Identity);

        // What each layer of the drawing holds, under its own name; then the user's layers are
        // read as Plan2BIM layers.
        List<(string Handle, string Layer)> sourceLayers = document.Entities.All
            .Select(e => (e.Handle, e.Layer?.Name ?? string.Empty)).ToList();
        IReadOnlyList<LayerMapping> mappedLayers = DxfLayerMapping.Apply(document, _layerRules.Map, _layerRules.IsRead);

        // Lines, and on the wall layers the straight segments of polylines; arcs and circles there are curved walls.
        (IReadOnlyList<DxfLineModel> polylineLines, IReadOnlyList<DxfArcModel> arcs) = _curveReader.ReadCurves(document, _wallLayerRule.IsWallLayer);
        IReadOnlyList<ClassifiedDxfLine> classifiedLines = _importService.Import(document)
            .Concat(new DxfLineClassificationService(new DxfLineClassifier(_wallLayerRule)).Classify(polylineLines))
            .ToList();
        IReadOnlyList<CurvedWall> curvedWalls = _curvedWallFinder.Find(arcs, out IReadOnlyList<string> unpairedArcs);
        int wallCount = classifiedLines.Count(l => l.IsWallLayer);

        // Opening markers: jamb lines inside them are ignored and the wall runs through them.
        DxfOpeningReadResult markerResult = _openingReader.ReadMarkers(document);
        IReadOnlyList<OpeningMarker> markers = markerResult.Markers;
        IReadOnlyList<ClassifiedDxfLine> wallInput =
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

        var merged = mergedWithThickness.Select(m => m.Segment).ToList();
        var mergedThicknesses = mergedWithThickness.Select(m => m.ThicknessMm).ToList();
        IReadOnlyList<WallSolid2D> straightSolids = _footprintBuilder.BuildMany(merged, mergedThicknesses);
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

        if (writeOutput)
        {
            _simulationWriter.Write(document, outputPath!, merged, wallSolids, columns,
                openings.Openings.Select(o => o.Marker.Outline));
        }

        return (document, new Result
        {
            OutputPath = writeOutput ? outputPath : null,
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
            SkippedDwgEntities = _dxfReader.SkippedDwgEntities,
            MappedLayers = mappedLayers,
            LayerContents = CountByLayer(sourceLayers, markers)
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
    /// Assigns a thickness to every centerline by finding the closest parallel wall centerline
    /// (within 1 mm) that overlaps it. Ties prefer the thicker wall; centerlines without a match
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
