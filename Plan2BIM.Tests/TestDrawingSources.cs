using System.Runtime.CompilerServices;
using netDxf;
using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Openings;
using Plan2BIM.Core.Walls;
using Plan2BIM.Sources.Dwg;
using Plan2BIM.Sources.Dxf;

namespace Plan2BIM.Tests;

/// <summary>
/// The drawing sources of the tests: files are read with the DXF and DWG sources, as in the
/// add-in, and drawings the tests build with netDxf are read through the DXF source.
/// </summary>
internal static class TestDrawingSources
{
    /// <summary>Sets <see cref="DrawingReader.Default"/> before any test runs.</summary>
    [ModuleInitializer]
    internal static void Initialize() =>
        DrawingReader.Default = new DrawingReader(new DxfDrawingSource(), new DwgDrawingSource());

    /// <summary>A drawing built with netDxf, as the DXF source reads it.</summary>
    public static PlanDrawing ToPlan(this DxfDocument document) => DxfDrawingSource.FromDocument(document);

    /// <summary>Reads the lines of a netDxf drawing.</summary>
    public static IReadOnlyList<PlanLineModel> ReadLines(this PlanGeometryReader reader, DxfDocument document) =>
        reader.ReadLines(document.ToPlan());

    /// <summary>Reads the curves of a netDxf drawing.</summary>
    public static (IReadOnlyList<PlanLineModel> Lines, IReadOnlyList<PlanArcModel> Arcs) ReadCurves(
        this PlanGeometryReader reader, DxfDocument document, Func<string?, bool> onLayer) =>
        reader.ReadCurves(document.ToPlan(), onLayer);

    /// <summary>Reads the columns of a netDxf drawing.</summary>
    public static IReadOnlyList<ColumnModel> ReadColumns(this ColumnReader reader, DxfDocument document) =>
        reader.ReadColumns(document.ToPlan());

    /// <summary>Reads the opening markers of a netDxf drawing.</summary>
    public static OpeningReadResult ReadMarkers(this OpeningReader reader, DxfDocument document) =>
        reader.ReadMarkers(document.ToPlan());

    /// <summary>Reads the floors of a netDxf drawing.</summary>
    public static FloorReadResult Read(this FloorReader reader, DxfDocument document) =>
        reader.Read(document.ToPlan());

    /// <summary>Classifies the lines of a netDxf drawing.</summary>
    public static IReadOnlyList<ClassifiedLine> Import(this LineImportService service, DxfDocument document) =>
        service.Import(document.ToPlan());
}
