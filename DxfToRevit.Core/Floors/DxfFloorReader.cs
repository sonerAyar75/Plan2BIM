using DxfToRevit.Core.Dxf;
using netDxf.Entities;
using netDxf;

namespace DxfToRevit.Core.Floors;

/// <summary>
/// Reads slabs and floor finishes from the floor layers (see <see cref="FloorLayerRule"/>):
/// closed 2D polylines (arcs kept) and circles, in world coordinates (see <see cref="DxfPlanCoordinates"/>).
/// </summary>
/// <remarks>
/// Outlines are grouped by layer. Within a layer, an outline inside another one is a hole of it
/// (a shaft or a stair), an outline inside a hole is a new floor again, and so on. A polyline
/// counts as closed when its closed flag is set or its first and last vertices are within
/// <see cref="ClosureToleranceMm"/>. Open polylines and layers whose name cannot be read are
/// reported; outlines smaller than <see cref="MinAreaMm2"/> are ignored as drawing noise.
/// Slabs are numbered <c>S001</c>, <c>S002</c>, ... and finishes <c>F001</c>, ... in drawing order.
/// </remarks>
public sealed class DxfFloorReader
{
    private readonly FloorLayerRule _layerRule;

    /// <summary>Creates the reader.</summary>
    /// <param name="layerRule">Floor layer rule; the default rule when <c>null</c>.</param>
    public DxfFloorReader(FloorLayerRule? layerRule = null)
    {
        _layerRule = layerRule ?? new FloorLayerRule();
    }

    /// <summary>Maximum distance (mm) between the first and last vertex for an open polyline to count as closed.</summary>
    public double ClosureToleranceMm { get; init; } = 1.0;

    /// <summary>Minimum outline area (mm²) for an outline to be read.</summary>
    public double MinAreaMm2 { get; init; } = 100.0;

    /// <summary>Reads every slab and finish of the document.</summary>
    /// <param name="document">Loaded DXF document.</param>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is <c>null</c>.</exception>
    public DxfFloorReadResult Read(DxfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var issues = new List<FloorIssue>();
        var outlines = new List<Outline>();
        var invalidLayers = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (Polyline2D poly in document.Entities.Polylines2D)
        {
            if (!_layerRule.IsFloorLayer(poly.Layer?.Name))
                continue;

            bool inPlan = DxfPlanCoordinates.TryGetPlanVertices(poly, out List<Vector2> vertices, out List<double> bulges);
            Vector2 location = vertices.Count > 0 ? vertices[0] : RawFirstVertex(poly);
            if (!TryGetLayer(poly.Layer?.Name, poly.Handle, location, issues, invalidLayers, out FloorLayerName? layer))
                continue;

            if (!inPlan)
            {
                issues.Add(NotInPlan(poly.Handle, location, poly.Layer!.Name));
                continue;
            }

            if (!TryBuildLoop(vertices, bulges, poly.IsClosed, out FloorLoop? loop))
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.NotClosed,
                    poly.Handle,
                    location,
                    $"Polyline on layer {poly.Layer!.Name} is not closed and was ignored."));
                continue;
            }

            if (loop!.Area >= MinAreaMm2)
                outlines.Add(new Outline(outlines.Count, poly.Layer!.Name, poly.Handle, layer!, loop));
        }

        foreach (Circle circle in document.Entities.Circles)
        {
            var center = new Vector2(circle.Center.X, circle.Center.Y);
            if (!TryGetLayer(circle.Layer?.Name, circle.Handle, center, issues, invalidLayers, out FloorLayerName? layer))
                continue;
            if (!DxfPlanCoordinates.IsInPlan(circle.Normal))
            {
                issues.Add(NotInPlan(circle.Handle, center, circle.Layer!.Name));
                continue;
            }

            if (circle.Radius <= 0)
                continue;

            var loop = FloorLoop.FromCircle(center, circle.Radius);
            if (loop.Area >= MinAreaMm2)
                outlines.Add(new Outline(outlines.Count, circle.Layer!.Name, circle.Handle, layer!, loop));
        }

        var slabs = new List<SlabModel>();
        var finishes = new List<FloorFinishModel>();
        foreach ((Outline outer, List<FloorLoop> holes) in BuildBoundaries(outlines))
        {
            var boundary = new FloorBoundary(outer.Loop, holes);
            if (outer.Layer.Kind == FloorLayerKind.Slab)
            {
                slabs.Add(new SlabModel($"S{slabs.Count + 1:D3}", outer.LayerName, outer.Handle, boundary, outer.Layer.ThicknessMm));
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

        return new DxfFloorReadResult(slabs, finishes, issues);
    }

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
        if (!_layerRule.IsFloorLayer(layerName))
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
    /// Builds the loop of a closed polyline from its plan vertices and bulges, without a repeated
    /// closing vertex.
    /// </summary>
    private bool TryBuildLoop(List<Vector2> vertices, List<double> bulges, bool flaggedClosed, out FloorLoop? loop)
    {
        loop = null;
        if (vertices.Count < 2)
            return false;

        bool geometricallyClosed = Vector2.Distance(vertices[0], vertices[^1]) <= ClosureToleranceMm;
        if (!flaggedClosed && !geometricallyClosed)
            return false;

        while (vertices.Count > 2 && Vector2.Distance(vertices[0], vertices[^1]) <= ClosureToleranceMm)
        {
            vertices.RemoveAt(vertices.Count - 1);
            bulges.RemoveAt(bulges.Count - 1);
        }

        try
        {
            loop = new FloorLoop(vertices, bulges);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    /// <summary>
    /// Nests the outlines of each layer: an outline's parent is the smallest outline of the same
    /// layer enclosing it. Outlines at an even depth are floors; those at an odd depth are holes
    /// of their parent.
    /// </summary>
    private List<(Outline Outer, List<FloorLoop> Holes)> BuildBoundaries(List<Outline> outlines)
    {
        var floors = new Dictionary<Outline, List<FloorLoop>>();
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
                    floors[current] = new List<FloorLoop>();
            }

            foreach (Outline outline in bySize.Where(o => depth[o] % 2 == 1))
                floors[parent[outline]!].Add(outline.Loop);
        }

        return floors
            .OrderBy(f => f.Key.Order)
            .Select(f => (f.Key, f.Value))
            .ToList();
    }

    /// <summary>First vertex of the polyline in its own coordinates, for reporting one that is not in the plan.</summary>
    private static Vector2 RawFirstVertex(Polyline2D poly) =>
        poly.Vertexes.Count > 0 ? new Vector2(poly.Vertexes[0].Position.X, poly.Vertexes[0].Position.Y) : Vector2.Zero;

    /// <summary>One closed outline on a floor layer, with its drawing order.</summary>
    private sealed record Outline(int Order, string LayerName, string Handle, FloorLayerName Layer, FloorLoop Loop);
}
