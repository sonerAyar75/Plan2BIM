using Plan2BIM.Core.Drawings;
using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Walls;
using Plan2BIM.Tests.Openings;
using Plan2BIM.Sources.Dwg;

namespace Plan2BIM.Tests.Pipeline;

/// <summary>
/// DWG files are read with ACadSharp into the drawing model the readers work on
/// (<see cref="DwgDrawingSource"/>): the template saved as DWG in AutoCAD
/// (<c>Samples/Plan2BIM-Template.dwg</c>) must read exactly like the DXF.
/// </summary>
public sealed class DwgReadingTests
{
    private readonly string _dxf = OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dxf");
    private readonly string _dwg = OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dwg");

    [Fact]
    public void Template_AsDwg_WallsColumnsOpeningsLikeTheDxf()
    {
        CenterLinePipeline.Result dxf = new CenterLinePipeline().Analyze(_dxf);
        CenterLinePipeline.Result dwg = new CenterLinePipeline().Analyze(_dwg);

        Assert.Equal(Walls(dxf), Walls(dwg));
        Assert.Equal((dxf.CurvedWallCount, dxf.Columns.Count, dxf.OpeningMarkerCount), (dwg.CurvedWallCount, dwg.Columns.Count, dwg.OpeningMarkerCount));
        Assert.Equal(Openings(dxf), Openings(dwg));   // the dynamic door, window and opening blocks are found by their names
        Assert.Equal(dxf.OpeningIssues.Select(i => i.Code).Order(), dwg.OpeningIssues.Select(i => i.Code).Order());
    }

    [Fact]
    public void Template_AsDwg_FloorsLevelsAndLabelsLikeTheDxf()
    {
        FloorReadResult dxf = new FloorReader().Read(DrawingReader.Default.Read(_dxf));
        FloorReadResult dwg = new FloorReader().Read(DrawingReader.Default.Read(_dwg));

        Assert.Equal(Outlines(dxf.Slabs.Select(s => s.Boundary)), Outlines(dwg.Slabs.Select(s => s.Boundary)));
        Assert.Equal(Outlines(dxf.Finishes.Select(f => f.Boundary)), Outlines(dwg.Finishes.Select(f => f.Boundary)));
        Assert.Equal(dxf.Labels.Select(l => (l.Code, l.RoomName)).Order(), dwg.Labels.Select(l => (l.Code, l.RoomName)).Order());
        Assert.Equal(dxf.LevelMarks.Select(m => (m.Text, Round(m.PositionMm))).Order(), dwg.LevelMarks.Select(m => (m.Text, Round(m.PositionMm))).Order());
        Assert.Equal((dxf.Zones.Count, dxf.Slopes.Count, dxf.Ramps.Count, dxf.RampLines.Count), (dwg.Zones.Count, dwg.Slopes.Count, dwg.Ramps.Count, dwg.RampLines.Count));
    }

    [Fact]
    public void DwgSource_ReadsTheTemplate_AndListsWhatItLeftOut()
    {
        PlanDrawing drawing = DrawingReader.Default.Read(_dwg);

        Assert.NotEmpty(drawing.OfType<DrawingLine>());
        Assert.Contains(drawing.Layers, l => l.Name == "WALL-20");
        Assert.DoesNotContain(drawing.SkippedEntities.Keys, k => k is "Line" or "Arc" or "Circle" or "LwPolyline" or "Insert" or "TextEntity" or "MText");
    }

    /// <summary>The DWG keeps the handles AutoCAD gave the entities, as the DXF saved from it does.</summary>
    [Fact]
    public void DwgSource_KeepsTheHandlesOfTheDrawing()
    {
        PlanDrawing dxf = DrawingReader.Default.Read(_dxf);
        PlanDrawing dwg = DrawingReader.Default.Read(_dwg);

        Assert.Equal(
            dxf.OfType<DrawingBlockReference>().Select(i => (i.Handle, i.BlockName)).Order(),
            dwg.OfType<DrawingBlockReference>().Select(i => (i.Handle, i.BlockName)).Order());
    }

    /// <summary>
    /// A point stored in an entity's own coordinates: unchanged for +Z, mirrored in X for −Z
    /// (AutoCAD's arbitrary axis algorithm), and in the entity's plane when tilted.
    /// </summary>
    [Fact]
    public void ObjectCoordinates_ToWorld()
    {
        Assert.Equal((1000.0, 200.0, 0.0), ObjectCoordinates.ToWorld((0, 0, 1), (1000, 200, 0)));
        Assert.Equal((-1000.0, 200.0, 0.0), ObjectCoordinates.ToWorld((0, 0, -1), (1000, 200, 0)));

        (double x, double y, double z) = ObjectCoordinates.ToWorld((1, 0, 0), (100, 0, 0));
        Assert.Equal((0.0, 100.0, 0.0), (Math.Round(x, 9), Math.Round(y, 9), Math.Round(z, 9)));
    }

    private static List<string> Walls(CenterLinePipeline.Result result) =>
        result.WallSolids
            .Select(w => $"{w.ThicknessMm:F0} {Round(w.CenterLine.Start)} {Round(w.CenterLine.End)} {(w.IsCurved ? $"r{w.CenterArc!.Radius:F0}" : "")}")
            .Order()
            .ToList();

    private static List<string> Openings(CenterLinePipeline.Result result) =>
        result.Openings.Select(o => $"{o.Marker.BlockName} {Round(o.Marker.Outline.Aggregate((a, b) => a + b) / o.Marker.Outline.Count)}").Order().ToList();

    private static List<string> Outlines(IEnumerable<FloorBoundary> boundaries) =>
        boundaries.Select(b => $"{b.Area / 1e6:F3} {b.Holes.Count} {Round(b.Outer.Centroid)}").Order().ToList();

    private static string Round(Vector2 p) => $"({Math.Round(p.X):F0},{Math.Round(p.Y):F0})";
}
