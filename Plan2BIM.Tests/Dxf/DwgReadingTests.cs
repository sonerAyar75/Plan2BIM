using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Dxf;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Walls;
using Plan2BIM.Tests.Openings;
using netDxf;

namespace Plan2BIM.Tests.Dxf;

/// <summary>
/// DWG files are read with ACadSharp and turned into the document the readers work on
/// (<see cref="DwgDocumentConverter"/>): the template saved as DWG in AutoCAD
/// (<c>Samples/Plan2BIM-Template.dwg</c>) must read exactly like the DXF.
/// </summary>
public sealed class DwgReadingTests
{
    private readonly string _dxf = OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dxf");
    private readonly string _dwg = OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dwg");

    [Fact]
    public void Template_AsDwg_WallsColumnsOpeningsLikeTheDxf()
    {
        DxfCenterLinePipeline.Result dxf = new DxfCenterLinePipeline().Analyze(_dxf);
        DxfCenterLinePipeline.Result dwg = new DxfCenterLinePipeline().Analyze(_dwg);

        Assert.Equal(Walls(dxf), Walls(dwg));
        Assert.Equal((dxf.CurvedWallCount, dxf.Columns.Count, dxf.OpeningMarkerCount), (dwg.CurvedWallCount, dwg.Columns.Count, dwg.OpeningMarkerCount));
        Assert.Equal(Openings(dxf), Openings(dwg));   // the dynamic door, window and opening blocks are found by their names
        Assert.Equal(dxf.OpeningIssues.Select(i => i.Code).Order(), dwg.OpeningIssues.Select(i => i.Code).Order());
    }

    [Fact]
    public void Template_AsDwg_FloorsLevelsAndLabelsLikeTheDxf()
    {
        DxfFloorReadResult dxf = new DxfFloorReader().Read(new DxfReader().Read(_dxf));
        DxfFloorReadResult dwg = new DxfFloorReader().Read(new DxfReader().Read(_dwg));

        Assert.Equal(Outlines(dxf.Slabs.Select(s => s.Boundary)), Outlines(dwg.Slabs.Select(s => s.Boundary)));
        Assert.Equal(Outlines(dxf.Finishes.Select(f => f.Boundary)), Outlines(dwg.Finishes.Select(f => f.Boundary)));
        Assert.Equal(dxf.Labels.Select(l => (l.Code, l.RoomName)).Order(), dwg.Labels.Select(l => (l.Code, l.RoomName)).Order());
        Assert.Equal(dxf.LevelMarks.Select(m => (m.Text, Round(m.PositionMm))).Order(), dwg.LevelMarks.Select(m => (m.Text, Round(m.PositionMm))).Order());
        Assert.Equal((dxf.Zones.Count, dxf.Slopes.Count, dxf.Ramps.Count, dxf.RampLines.Count), (dwg.Zones.Count, dwg.Slopes.Count, dwg.Ramps.Count, dwg.RampLines.Count));
    }

    [Fact]
    public void DxfReader_TellsDwgByItsExtension_AndListsWhatItLeftOut()
    {
        Assert.True(DxfReader.IsDwg("a.DWG"));
        Assert.False(DxfReader.IsDwg("a.dxf"));

        var reader = new DxfReader();
        DxfDocument document = reader.Read(_dwg);
        Assert.NotEmpty(document.Entities.Lines);
        Assert.Contains(document.Layers, l => l.Name == "WALL-20");
        Assert.DoesNotContain(reader.SkippedDwgEntities.Keys, k => k is "Line" or "Arc" or "Circle" or "LwPolyline" or "Insert" or "TextEntity" or "MText");
    }

    private static List<string> Walls(DxfCenterLinePipeline.Result result) =>
        result.WallSolids
            .Select(w => $"{w.ThicknessMm:F0} {Round(w.CenterLine.Start)} {Round(w.CenterLine.End)} {(w.IsCurved ? $"r{w.CenterArc!.Radius:F0}" : "")}")
            .Order()
            .ToList();

    private static List<string> Openings(DxfCenterLinePipeline.Result result) =>
        result.Openings.Select(o => $"{o.Marker.BlockName} {Round(o.Marker.Outline.Aggregate((a, b) => a + b) / o.Marker.Outline.Count)}").Order().ToList();

    private static List<string> Outlines(IEnumerable<FloorBoundary> boundaries) =>
        boundaries.Select(b => $"{b.Area / 1e6:F3} {b.Holes.Count} {Round(b.Outer.Centroid)}").Order().ToList();

    private static string Round(Vector2 p) => $"({Math.Round(p.X):F0},{Math.Round(p.Y):F0})";
}
