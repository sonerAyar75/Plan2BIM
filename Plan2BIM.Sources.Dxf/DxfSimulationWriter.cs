using netDxf;
using netDxf.Entities;
using netDxf.Tables;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Walls;

namespace Plan2BIM.Sources.Dxf;

/// <summary>
/// Writes the pre-Revit DXF simulation: the drawing plus the computed centre lines, closed wall
/// footprints, column sections and recognised openings on their own layers, so the result can be
/// checked in any CAD viewer before importing into Revit.
/// </summary>
public sealed class DxfSimulationWriter
{
    /// <summary>Layer that receives the wall centre lines.</summary>
    public const string CenterLineLayer = "WALL-CENTERLINE";

    /// <summary>Layer that receives the closed wall footprints.</summary>
    public const string WallSolidLayer = "WALL-SOLID";

    /// <summary>Layer that receives the column sections.</summary>
    public const string ColumnSimLayer = "COLUMN-SIM";

    /// <summary>Layer that receives the recognised opening rectangles.</summary>
    public const string OpeningSimLayer = "OPENING-SIM";

    /// <summary>
    /// The default output path: <c>&lt;input&gt;_centerline.dxf</c> next to the input file.
    /// </summary>
    /// <param name="inputPath">Path of the drawing file.</param>
    public static string DefaultOutputPath(string inputPath) =>
        Path.Combine(Path.GetDirectoryName(inputPath) ?? ".", Path.GetFileNameWithoutExtension(inputPath) + "_centerline.dxf");

    /// <summary>Writes the analysed drawing with its simulation layers.</summary>
    /// <param name="drawing">The analysed drawing (<see cref="CenterLinePipeline.AnalyzeDrawing(string)"/>).</param>
    /// <param name="outputPath">Output DXF path; missing directories are created.</param>
    /// <exception cref="ArgumentNullException"><paramref name="drawing"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException"><paramref name="outputPath"/> is empty.</exception>
    public void Write(AnalyzedDrawing drawing, string outputPath)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        CenterLinePipeline.Result result = drawing.Analysis;
        Write(DxfDrawingWriter.ToDocument(drawing.Plan), outputPath, result.CenterLines, result.WallSolids, result.Columns,
            result.Openings.Select(o => o.Marker.Outline));
    }

    /// <summary>
    /// Adds the simulation entities to a document and saves it to <paramref name="outputPath"/>.
    /// The document is modified in place.
    /// </summary>
    /// <param name="document">Document to extend (modified in place).</param>
    /// <param name="outputPath">Output DXF path; missing directories are created.</param>
    /// <param name="centerLines">Wall centre lines; degenerate segments are skipped.</param>
    /// <param name="wallSolids">Wall footprints.</param>
    /// <param name="columns">Column sections.</param>
    /// <param name="openingOutlines">Recognised opening rectangles; none when <c>null</c>.</param>
    /// <exception cref="ArgumentException"><paramref name="outputPath"/> is empty.</exception>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public void Write(
        DxfDocument document,
        string outputPath,
        IEnumerable<LineSegment2D> centerLines,
        IEnumerable<WallSolid2D> wallSolids,
        IEnumerable<ColumnModel> columns,
        IEnumerable<IReadOnlyList<Plan2BIM.Core.Geometry.Vector2>>? openingOutlines = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);
        ArgumentNullException.ThrowIfNull(centerLines);
        ArgumentNullException.ThrowIfNull(wallSolids);
        ArgumentNullException.ThrowIfNull(columns);

        Layer clLayer = GetOrAddLayer(document, CenterLineLayer);
        Layer solidLayer = GetOrAddLayer(document, WallSolidLayer);
        Layer colLayer = GetOrAddLayer(document, ColumnSimLayer);

        foreach (LineSegment2D segment in centerLines)
        {
            if (segment.IsDegenerate)
                continue;

            document.Entities.Add(new Line(
                new Vector3(segment.Start.X, segment.Start.Y, 0),
                new Vector3(segment.End.X, segment.End.Y, 0))
            {
                Layer = clLayer
            });
        }

        foreach (WallSolid2D solid in wallSolids)
            document.Entities.Add(CreateClosedPolyline(solid.Outline, solidLayer));

        foreach (ColumnModel column in columns)
            document.Entities.Add(CreateClosedPolyline(column.Outline, colLayer));

        if (openingOutlines is not null)
        {
            Layer openingLayer = GetOrAddLayer(document, OpeningSimLayer);
            foreach (IReadOnlyList<Plan2BIM.Core.Geometry.Vector2> outline in openingOutlines)
                document.Entities.Add(CreateClosedPolyline(outline, openingLayer));
        }

        string? dir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        document.Save(outputPath);
    }

    /// <summary>Returns the layer with the given name, creating it when missing.</summary>
    private static Layer GetOrAddLayer(DxfDocument document, string name)
    {
        if (document.Layers.Contains(name))
            return document.Layers[name];
        return document.Layers.Add(new Layer(name));
    }

    /// <summary>Creates a closed 2D polyline through the outline vertices on the given layer.</summary>
    private static Polyline2D CreateClosedPolyline(IReadOnlyList<Plan2BIM.Core.Geometry.Vector2> outline, Layer layer) =>
        new(outline.Select(p => new netDxf.Vector2(p.X, p.Y)).ToList(), isClosed: true) { Layer = layer };
}
