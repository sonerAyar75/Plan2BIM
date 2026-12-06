using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// Reads slabs and floor finishes from the floor layers (see <see cref="FloorLayerRule"/>):
/// closed 2D polylines (arcs kept) and circles, in world coordinates (see <see cref="PlanDrawing"/>).
/// </summary>
/// <remarks>
/// Outlines are grouped by layer. Within a layer, an outline inside another one is a hole of it
/// (a shaft or a stair), an outline inside a hole is a new floor again, and so on. A polyline
/// counts as closed when its closed flag is set or its first and last vertices are within
/// <see cref="ClosureToleranceMm"/>. Open polylines, polylines without area, outlines that cross
/// themselves and layers whose name cannot be read are reported, as are holes touching the outline
/// of their floor; outlines smaller than <see cref="MinAreaMm2"/> are ignored as drawing noise.
/// Slabs are numbered <c>S001</c>, <c>S002</c>, ... and finishes <c>F001</c>, ... in drawing order.
/// Texts on finish layers are room labels (<see cref="RoomFinishLabel"/>, <c>R001</c>, ...): the
/// room they stand in gets that finish. Lines and polylines on <see cref="RoomSeparationLayers"/>
/// close rooms where there is no wall. Closed outlines on <see cref="ZoneLayers"/> are zones, parts
/// of a room with a finish of their own (<see cref="FloorZonePlanner"/>). Levels written on slab
/// layers (texts such as <c>-0.25</c>) are slab levels: they turn the hole they stand in into a
/// slab step (<see cref="SlabStepPlanner"/>); other texts on slab layers are ignored. Outlines on
/// <see cref="SlopeLayers"/> are sloped areas and drains, lines there their creases; outlines on
/// <see cref="RampLayers"/> are ramps, a line in each its running line.
/// </remarks>
public sealed class FloorReader
{
    private readonly FloorLayerRule _layerRule;

    /// <summary>Creates the reader.</summary>
    /// <param name="layerRule">Floor layer rule; the default rule when <c>null</c>.</param>
    public FloorReader(FloorLayerRule? layerRule = null)
    {
        _layerRule = layerRule ?? new FloorLayerRule();
    }

    /// <summary>Maximum distance (mm) between the first and last vertex for an open polyline to count as closed.</summary>
    public double ClosureToleranceMm { get; init; } = 1.0;

    /// <summary>Minimum outline area (mm²) for an outline to be read.</summary>
    public double MinAreaMm2 { get; init; } = 100.0;

    /// <summary>Reads every slab and finish of the drawing.</summary>
    /// <param name="drawing">The drawing.</param>
    /// <exception cref="ArgumentNullException"><paramref name="drawing"/> is <c>null</c>.</exception>
    public FloorReadResult Read(PlanDrawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);

        var issues = new List<FloorIssue>();
        var outlines = new List<Outline>();
        var invalidLayers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var zones = new List<FloorZoneOutline>();
        var fills = new List<FloorFillOutline>();
        var slopes = new List<FloorSlopeOutline>();
        var slopeLines = new List<FloorSlopeLine>();
        var ramps = new List<FloorSlopeOutline>();
        var rampLines = new List<FloorSlopeLine>();
        foreach (DrawingPolyline poly in drawing.OfType<DrawingPolyline>())
        {
            bool zone = IsZoneLayer(poly.Layer);
            string? fill = FillCode(poly.Layer);
            bool ramp = IsRampLayer(poly.Layer);
            bool slope = ramp || IsSlopeLayer(poly.Layer);
            if (!zone && !slope && fill is null && (!_layerRule.IsFloorLayer(poly.Layer) || IsLevelMarkLayer(poly.Layer)))
                continue;

            bool inPlan = poly.IsInPlan;
            List<Vector2> vertices = poly.Points.ToList();
            List<double> bulges = poly.Vertices.Select(v => v.Bulge).ToList();
            Vector2 location = vertices.Count > 0 ? vertices[0] : Vector2.Zero;
            FloorLayerName? layer = null;
            if (!zone && !slope && fill is null && !TryGetLayer(poly.Layer, poly.Handle, location, issues, invalidLayers, out layer))
                continue;

            if (!inPlan)
            {
                issues.Add(NotInPlan(poly.Handle, location, poly.Layer));
                continue;
            }

            // An open polyline on the slope layer is made of crease lines.
            if (slope && !poly.IsClosed && vertices.Count >= 2 && Vector2.Distance(vertices[0], vertices[^1]) > ClosureToleranceMm)
            {
                for (int i = 0; i + 1 < vertices.Count; i++)
                    (ramp ? rampLines : slopeLines).Add(new FloorSlopeLine(poly.Handle, vertices[i], vertices[i + 1]));
                continue;
            }

            LoopResult built = TryBuildLoop(vertices, bulges, poly.IsClosed, out FloorLoop? loop);
            if (built == LoopResult.SelfIntersecting || (built == LoopResult.Built && loop!.Area >= MinAreaMm2 && loop.IsSelfIntersecting()))
            {
                issues.Add(FloorIssue.Error(
                    FloorIssueCode.SelfIntersecting,
                    poly.Handle,
                    location,
                    $"Polyline on layer {poly.Layer} crosses or touches itself and was ignored."));
                continue;
            }

            if (built != LoopResult.Built)
            {
                issues.Add(FloorIssue.Warning(
                    built == LoopResult.NotClosed ? FloorIssueCode.NotClosed : FloorIssueCode.NoArea,
                    poly.Handle,
                    location,
                    built == LoopResult.NotClosed
                        ? $"Polyline on layer {poly.Layer} is not closed and was ignored."
                        : $"Polyline on layer {poly.Layer} encloses no area and was ignored."));
                continue;
            }

            if (loop!.Area < MinAreaMm2)
                continue;

            if (zone)
                zones.Add(new FloorZoneOutline(poly.Handle, poly.Layer, loop));
            else if (slope)
                (ramp ? ramps : slopes).Add(new FloorSlopeOutline(poly.Handle, poly.Layer, loop));
            else if (fill is not null)
                fills.Add(new FloorFillOutline(poly.Handle, poly.Layer, fill, loop));
            else
                outlines.Add(new Outline(outlines.Count, poly.Layer, poly.Handle, layer!, loop));
        }

        foreach (DrawingCircle circle in drawing.OfType<DrawingCircle>())
        {
            Vector2 center = circle.Center;
            bool zone = IsZoneLayer(circle.Layer);
            string? fill = FillCode(circle.Layer);
            bool ramp = IsRampLayer(circle.Layer);
            bool slope = ramp || IsSlopeLayer(circle.Layer);
            FloorLayerName? layer = null;
            if (!zone && !slope && fill is null && !TryGetLayer(circle.Layer, circle.Handle, center, issues, invalidLayers, out layer))
                continue;
            if (!circle.IsInPlan)
            {
                issues.Add(NotInPlan(circle.Handle, center, circle.Layer));
                continue;
            }

            if (circle.Radius <= 0)
                continue;

            var loop = FloorLoop.FromCircle(center, circle.Radius);
            if (loop.Area < MinAreaMm2)
                continue;
            if (zone)
                zones.Add(new FloorZoneOutline(circle.Handle, circle.Layer, loop));
            else if (slope)
                (ramp ? ramps : slopes).Add(new FloorSlopeOutline(circle.Handle, circle.Layer, loop, center));
            else if (fill is not null)
                fills.Add(new FloorFillOutline(circle.Handle, circle.Layer, fill, loop));
            else
                outlines.Add(new Outline(outlines.Count, circle.Layer, circle.Handle, layer!, loop));
        }

        var slabs = new List<SlabModel>();
        var finishes = new List<FloorFinishModel>();
        foreach ((Outline outer, List<Outline> holeOutlines) in BuildBoundaries(outlines))
        {
            ReportTouchingHoles(outer, holeOutlines, issues);
            var boundary = new FloorBoundary(outer.Loop, holeOutlines.Select(h => h.Loop).ToList());
            if (outer.Layer.Kind == FloorLayerKind.Slab)
            {
                slabs.Add(new SlabModel($"S{slabs.Count + 1:D3}", outer.LayerName, outer.Handle, boundary, outer.Layer.ThicknessMm)
                {
                    HoleHandles = holeOutlines.Select(h => h.Handle).ToList()
                });
            }
            else
            {
                finishes.Add(new FloorFinishModel(
                    $"F{finishes.Count + 1:D3}",
                    outer.LayerName,
                    outer.Handle,
                    boundary,
                    outer.Layer.Code!,
                    outer.Layer.ThicknessMm));
            }
        }

        List<RoomFinishLabel> labels = ReadLabels(drawing, issues, invalidLayers);
        return new FloorReadResult(slabs, finishes, issues)
        {
            Labels = labels,
            Separations = ReadSeparations(drawing),
            LevelMarks = ReadLevelMarks(drawing, issues),
            SlabLevels = ReadSlabLevels(drawing, issues),
            Zones = zones,
            Fills = fills,
            Slopes = slopes,
            SlopeLines = slopeLines.Concat(ReadLines(drawing, IsSlopeLayer)).ToList(),
            Ramps = ramps,
            RampLines = rampLines.Concat(ReadLines(drawing, IsRampLayer)).ToList()
        };
    }

    /// <summary>
    /// Layers of the zone outlines (case-insensitive): parts of rooms with a finish of their own,
    /// given by the label standing in each (see <see cref="FloorZonePlanner"/>).
    /// </summary>
    public IReadOnlyList<string> ZoneLayers { get; init; } = new[] { "FLOOR-ZONE" };

    /// <summary>Whether a layer is a zone layer.</summary>
    private bool IsZoneLayer(string? layerName) =>
        layerName is not null &&
        ZoneLayers.Any(l => string.Equals(l, layerName.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Name of the fill layers (case-insensitive): <c>FLOOR-FILL</c>, or <c>FLOOR-FILL-&lt;code&gt;</c> with
    /// the material of the fill, for example <c>FLOOR-FILL-BRICK</c>. Their closed outlines are the
    /// bodies of raised floors built on the slab (see <see cref="RaisedFloorPlanner"/>).
    /// </summary>
    public string FillLayerName { get; init; } = "FLOOR-FILL";

    /// <summary>The material code of a fill layer (<c>FILL</c> for the bare name); <c>null</c> for other layers.</summary>
    private string? FillCode(string? layerName)
    {
        string name = layerName?.Trim() ?? string.Empty;
        if (string.Equals(name, FillLayerName, StringComparison.OrdinalIgnoreCase))
            return "FILL";
        if (!name.StartsWith(FillLayerName + "-", StringComparison.OrdinalIgnoreCase))
            return null;
        string code = name[(FillLayerName.Length + 1)..].Trim();
        return code.Length == 0 ? "FILL" : code.ToUpperInvariant();
    }

    /// <summary>
    /// Layers of the sloped areas (case-insensitive): closed outlines are sloped areas such as
    /// showers and the drains in them, lines are their creases (see <see cref="FloorSlopePlanner"/>).
    /// </summary>
    public IReadOnlyList<string> SlopeLayers { get; init; } = new[] { "FLOOR-SLOPE" };

    /// <summary>Whether a layer is a slope layer.</summary>
    private bool IsSlopeLayer(string? layerName) =>
        layerName is not null &&
        SlopeLayers.Any(l => string.Equals(l, layerName.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>Layers of the ramps (case-insensitive): closed outlines are ramps, a line in each its running line (see <see cref="FloorRampPlanner"/>).</summary>
    public IReadOnlyList<string> RampLayers { get; init; } = new[] { "FLOOR-RAMP" };

    /// <summary>Whether a layer is a ramp layer.</summary>
    private bool IsRampLayer(string? layerName) =>
        layerName is not null &&
        RampLayers.Any(l => string.Equals(l, layerName.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The lines on some layers, in the plan: creases of sloped areas, running lines of ramps.</summary>
    private List<FloorSlopeLine> ReadLines(PlanDrawing drawing, Func<string?, bool> onLayer) =>
        drawing.OfType<DrawingLine>()
            .Where(l => onLayer(l.Layer) && l.IsInPlan)
            .Select(l => new FloorSlopeLine(l.Handle, l.Start, l.End))
            .Where(l => Vector2.Distance(l.Start, l.End) > ClosureToleranceMm)
            .ToList();

    /// <summary>Layers whose lines and polylines separate rooms where there is no wall (case-insensitive).</summary>
    public IReadOnlyList<string> RoomSeparationLayers { get; init; } = new[] { "ROOM-SEPARATION" };

    /// <summary>Layers of the level marks (case-insensitive); not read as slab or finish layers.</summary>
    public IReadOnlyList<string> LevelMarkLayers { get; init; } = new[] { "FLOOR-LEVEL" };

    /// <summary>
    /// Reads the level marks: block references on the level mark layers, with the first attribute
    /// whose value is a level (<see cref="LevelMarkParser"/>), and texts on those layers. A block
    /// without such an attribute is reported; marks not lying in the plan are reported.
    /// </summary>
    private List<LevelMark> ReadLevelMarks(PlanDrawing drawing, List<FloorIssue> issues) =>
        ReadLevels(drawing, issues, IsLevelMarkLayer, reportInvalid: true, "L");

    /// <summary>
    /// Reads the slab levels: texts, and blocks with a level attribute, on slab layers, for example
    /// <c>-0.25</c> in the outline of a sunken part (see <see cref="SlabStepPlanner"/>). Other texts on
    /// slab layers are notes and are ignored.
    /// </summary>
    private List<LevelMark> ReadSlabLevels(PlanDrawing drawing, List<FloorIssue> issues) =>
        ReadLevels(drawing, issues, IsSlabLayer, reportInvalid: false, "SL");

    /// <summary>Whether a layer is a readable slab layer.</summary>
    private bool IsSlabLayer(string? layerName) =>
        _layerRule.IsFloorLayer(layerName) && !IsLevelMarkLayer(layerName) && !IsZoneLayer(layerName) && !IsSlopeLayer(layerName) && !IsRampLayer(layerName) && FillCode(layerName) is null &&
        _layerRule.TryParse(layerName, out FloorLayerName? layer) && layer!.Kind == FloorLayerKind.Slab;

    /// <summary>
    /// Reads the levels written on some layers: blocks with a level attribute and texts. With
    /// <paramref name="reportInvalid"/> a block or text without a level is reported; otherwise it is
    /// skipped. Levels not lying in the plan are reported.
    /// </summary>
    private List<LevelMark> ReadLevels(
        PlanDrawing drawing, List<FloorIssue> issues, Func<string?, bool> onLayer, bool reportInvalid, string prefix)
    {
        var marks = new List<LevelMark>();
        foreach (DrawingBlockReference insert in drawing.OfType<DrawingBlockReference>().Where(i => onLayer(i.Layer)))
        {
            Vector2 location = insert.Position;
            DrawingAttribute? level = insert.Attributes.FirstOrDefault(a => LevelMarkParser.TryParse(a.Value, out _));
            if (level is null && !reportInvalid)
                continue;

            if (!insert.IsInPlan)
            {
                issues.Add(NotInPlan(insert.Handle, location, insert.Layer));
                continue;
            }

            if (level is null)
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.InvalidLevelMark, insert.Handle, location,
                    $"Block {insert.BlockName} on layer {insert.Layer} has no attribute with a level " +
                    $"such as ±0.00, +0.30 or -0.02 (± only before zero) and was ignored; it reads " +
                    $"\"{string.Join("\", \"", insert.Attributes.Select(a => OneLine(a.Value)))}\"."));
                continue;
            }

            Add(insert.Handle, insert.Layer, location, level.Value);
        }

        foreach (DrawingText text in drawing.OfType<DrawingText>().Where(t => onLayer(t.Layer)))
        {
            bool isLevel = LevelMarkParser.TryParse(text.Value, out _);
            if (!isLevel && !reportInvalid)
                continue;

            if (!text.IsInPlan)
            {
                issues.Add(NotInPlan(text.Handle, text.Position, text.Layer));
                continue;
            }

            if (!isLevel)
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.InvalidLevelMark, text.Handle, text.Position,
                    $"Text \"{OneLine(text.Value)}\" on layer {text.Layer} is not a level such as ±0.00, +0.30 or -0.02 (± only before zero) and was ignored."));
                continue;
            }

            Add(text.Handle, text.Layer, text.Position, text.Value);
        }

        return marks;

        void Add(string handle, string layer, Vector2 location, string text)
        {
            LevelMarkParser.TryParse(text, out double mm);
            marks.Add(new LevelMark($"{prefix}{marks.Count + 1:D3}", layer, handle, location, mm, text.Trim()));
        }
    }

    /// <summary>Whether a layer is a level mark layer.</summary>
    private bool IsLevelMarkLayer(string? layerName) =>
        layerName is not null &&
        LevelMarkLayers.Any(l => string.Equals(l, layerName.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Reads the texts (TEXT and MTEXT) on finish layers: each gives its room a finish and a name.
    /// Texts on slab layers are ignored; texts not lying in the plan are reported.
    /// </summary>
    private List<RoomFinishLabel> ReadLabels(PlanDrawing drawing, List<FloorIssue> issues, HashSet<string> invalidLayers)
    {
        var labels = new List<RoomFinishLabel>();
        foreach (DrawingText text in drawing.OfType<DrawingText>())
        {
            if (!TryGetLayer(text.Layer, text.Handle, text.Position, issues, invalidLayers, out FloorLayerName? layer) ||
                layer!.Kind != FloorLayerKind.Finish)
                continue;

            if (!text.IsInPlan)
            {
                issues.Add(NotInPlan(text.Handle, text.Position, text.Layer));
                continue;
            }

            labels.Add(new RoomFinishLabel(
                $"R{labels.Count + 1:D3}", text.Layer, text.Handle, text.Position, layer.Code!, layer.ThicknessMm,
                OneLine(text.Value)));
        }

        return labels;
    }

    /// <summary>
    /// Reads the lines and the polyline segments of the room separation layers, in the plan. Arcs of
    /// polylines are replaced by their chords.
    /// </summary>
    private List<RoomSeparationLine> ReadSeparations(PlanDrawing drawing)
    {
        var lines = new List<RoomSeparationLine>();
        foreach (DrawingLine line in drawing.OfType<DrawingLine>().Where(l => IsSeparationLayer(l.Layer)))
            Add(line.Handle, line.Start, line.End);

        foreach (DrawingPolyline poly in drawing.OfType<DrawingPolyline>().Where(p => IsSeparationLayer(p.Layer) && p.IsInPlan))
        {
            IReadOnlyList<Vector2> vertices = poly.Points;
            for (int i = 0; i + 1 < vertices.Count; i++)
                Add(poly.Handle, vertices[i], vertices[i + 1]);
            if (poly.IsClosed && vertices.Count > 2)
                Add(poly.Handle, vertices[^1], vertices[0]);
        }

        return lines;

        void Add(string handle, Vector2 start, Vector2 end)
        {
            if (Vector2.Distance(start, end) > ClosureToleranceMm)
                lines.Add(new RoomSeparationLine(handle, start, end));
        }
    }

    /// <summary>Whether a layer is a room separation layer.</summary>
    private bool IsSeparationLayer(string? layerName) =>
        layerName is not null &&
        RoomSeparationLayers.Any(l => string.Equals(l, layerName.Trim(), StringComparison.OrdinalIgnoreCase));

    /// <summary>The text on one line: line breaks become spaces, repeated spaces one.</summary>
    private static string OneLine(string? text) =>
        string.Join(' ', (text ?? string.Empty).Split(new[] { '\r', '\n', '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>
    /// Reads the layer of a floor entity. A floor layer that cannot be read is reported once.
    /// </summary>
    /// <returns><c>true</c> for a readable slab or finish layer.</returns>
    private bool TryGetLayer(
        string? layerName,
        string handle,
        Vector2 location,
        List<FloorIssue> issues,
        HashSet<string> invalidLayers,
        out FloorLayerName? layer)
    {
        layer = null;
        if (!_layerRule.IsFloorLayer(layerName) || IsLevelMarkLayer(layerName) || IsZoneLayer(layerName) || IsSlopeLayer(layerName) || IsRampLayer(layerName) || FillCode(layerName) is not null)
            return false;
        if (_layerRule.TryParse(layerName, out layer))
            return true;

        if (invalidLayers.Add(layerName!.Trim()))
        {
            issues.Add(FloorIssue.Error(
                FloorIssueCode.InvalidLayerName,
                handle,
                location,
                $"Layer {layerName} is not a floor layer name such as " +
                $"{_layerRule.BaseNames[0]}-{_layerRule.StructuralKeyword}-15 or " +
                $"{_layerRule.BaseNames[0]}-{_layerRule.FinishKeyword}-CARPET-2; its outlines were ignored."));
        }

        return false;
    }

    /// <summary>Reports an entity whose normal is not ±Z.</summary>
    private static FloorIssue NotInPlan(string handle, Vector2 location, string layerName) =>
        FloorIssue.Warning(
            FloorIssueCode.NotInPlan,
            handle,
            location,
            $"Outline on layer {layerName} does not lie in the plan (its normal is not Z) and was ignored.");

    /// <summary>
    /// Warns about holes that touch the outline of their floor or another hole of it: the
    /// boundary is then not made of separate loops, which Revit may refuse.
    /// </summary>
    private void ReportTouchingHoles(Outline outer, List<Outline> holes, List<FloorIssue> issues)
    {
        for (int i = 0; i < holes.Count; i++)
        {
            Outline hole = holes[i];
            bool touches = hole.Loop.DistanceTo(outer.Loop) <= ClosureToleranceMm ||
                           holes.Where((_, j) => j != i).Any(other => hole.Loop.DistanceTo(other.Loop) <= ClosureToleranceMm);
            if (!touches)
                continue;

            issues.Add(FloorIssue.Warning(
                FloorIssueCode.HoleTouchesOutline,
                hole.Handle,
                hole.Loop.Centroid,
                $"Hole on layer {hole.LayerName} touches the outline of its floor or another hole; " +
                "Revit may refuse the floor. Keep holes apart from the outline."));
        }
    }

    /// <summary>
    /// Builds the loop of a closed polyline from its plan vertices and bulges, without a repeated
    /// closing vertex or repeated vertices.
    /// </summary>
    private LoopResult TryBuildLoop(List<Vector2> vertices, List<double> bulges, bool flaggedClosed, out FloorLoop? loop)
    {
        loop = null;
        if (vertices.Count < 2)
            return LoopResult.NotClosed;

        bool geometricallyClosed = Vector2.Distance(vertices[0], vertices[^1]) <= ClosureToleranceMm;
        if (!flaggedClosed && !geometricallyClosed)
            return LoopResult.NotClosed;

        while (vertices.Count > 2 && Vector2.Distance(vertices[0], vertices[^1]) <= ClosureToleranceMm)
        {
            vertices.RemoveAt(vertices.Count - 1);
            bulges.RemoveAt(bulges.Count - 1);
        }

        // A vertex repeated in a row starts a zero-length segment; the next vertex carries the bulge on.
        for (int k = vertices.Count - 2; k >= 0 && vertices.Count > 2; k--)
        {
            if (Vector2.Distance(vertices[k], vertices[k + 1]) <= RepeatedVertexToleranceMm)
            {
                vertices.RemoveAt(k);
                bulges.RemoveAt(k);
            }
        }

        try
        {
            loop = new FloorLoop(vertices, bulges);
            return LoopResult.Built;
        }
        catch (ArgumentException)
        {
            // A symmetric figure eight has no net area but is a crossing outline, not an empty one.
            bool straight = bulges.All(b => Math.Abs(b) < 1e-12);
            return straight && vertices.Count >= 4 && FloorLoop.IsSelfIntersecting(vertices)
                ? LoopResult.SelfIntersecting
                : LoopResult.NoArea;
        }
    }

    /// <summary>Distance (mm) within which consecutive vertices count as one.</summary>
    private const double RepeatedVertexToleranceMm = 0.01;

    /// <summary>
    /// Nests the outlines of each layer: an outline's parent is the smallest outline of the same
    /// layer enclosing it. Outlines at an even depth are floors; those at an odd depth are holes
    /// of their parent.
    /// </summary>
    private List<(Outline Outer, List<Outline> Holes)> BuildBoundaries(List<Outline> outlines)
    {
        var floors = new Dictionary<Outline, List<Outline>>();
        foreach (IGrouping<string, Outline> layer in outlines.GroupBy(o => o.LayerName, StringComparer.OrdinalIgnoreCase))
        {
            List<Outline> bySize = layer.OrderByDescending(o => o.Loop.Area).ToList();
            var depth = new Dictionary<Outline, int>();
            var parent = new Dictionary<Outline, Outline?>();
            for (int i = 0; i < bySize.Count; i++)
            {
                Outline current = bySize[i];
                Outline? enclosing = null;
                for (int j = i - 1; j >= 0; j--)
                {
                    if (bySize[j].Loop.Encloses(current.Loop, ClosureToleranceMm))
                    {
                        enclosing = bySize[j];
                        break;
                    }
                }

                parent[current] = enclosing;
                depth[current] = enclosing is null ? 0 : depth[enclosing] + 1;
                if (depth[current] % 2 == 0)
                    floors[current] = new List<Outline>();
            }

            foreach (Outline outline in bySize.Where(o => depth[o] % 2 == 1))
                floors[parent[outline]!].Add(outline);
        }

        return floors
            .OrderBy(f => f.Key.Order)
            .Select(f => (f.Key, f.Value))
            .ToList();
    }

    /// <summary>How building the loop of a polyline ended.</summary>
    private enum LoopResult
    {
        /// <summary>A loop was built.</summary>
        Built,

        /// <summary>The polyline is not closed.</summary>
        NotClosed,

        /// <summary>The closed polyline encloses no area.</summary>
        NoArea,

        /// <summary>The closed polyline crosses itself and its parts cancel out.</summary>
        SelfIntersecting
    }

    /// <summary>One closed outline on a floor layer, with its drawing order.</summary>
    private sealed record class Outline(int Order, string LayerName, string Handle, FloorLayerName Layer, FloorLoop Loop);
}
