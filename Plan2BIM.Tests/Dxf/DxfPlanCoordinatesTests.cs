using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Dxf;
using Plan2BIM.Core.Floors;
using netDxf.Entities;
using netDxf.Tables;
using netDxf;

namespace Plan2BIM.Tests.Dxf;

/// <summary>
/// Entities with a −Z normal are read where they appear in the plan.
/// </summary>
public sealed class DxfPlanCoordinatesTests
{
    private static readonly Vector3 Down = new(0, 0, -1);

    private static Polyline2D Polyline(Vector3 normal, params Polyline2DVertex[] vertices) =>
        new(vertices, isClosed: true) { Normal = normal };

    /// <summary>Saves and reloads the document, so the test sees what a DXF file holds.</summary>
    private static DxfDocument RoundTrip(DxfDocument doc)
    {
        string path = Path.Combine(Path.GetTempPath(), $"plan_{Guid.NewGuid():N}.dxf");
        try
        {
            Assert.True(doc.Save(path));
            return DxfDocument.Load(path);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryGetPlanVertices_NormalUp_Unchanged()
    {
        Polyline2D poly = Polyline(Vector3.UnitZ, new Polyline2DVertex(1000, 200, 0.5), new Polyline2DVertex(3000, 200));

        Assert.True(DxfPlanCoordinates.TryGetPlanVertices(poly, out List<Vector2> vertices, out List<double> bulges));

        Assert.Equal(1000, vertices[0].X, 6);
        Assert.Equal(200, vertices[0].Y, 6);
        Assert.Equal(0.5, bulges[0], 12);
    }

    [Fact]
    public void TryGetPlanVertices_NormalDown_MirrorsXAndFlipsBulge()
    {
        Polyline2D poly = Polyline(Down, new Polyline2DVertex(1000, 200, 0.5), new Polyline2DVertex(3000, 200));

        Assert.True(DxfPlanCoordinates.TryGetPlanVertices(poly, out List<Vector2> vertices, out List<double> bulges));

        Assert.Equal(-1000, vertices[0].X, 6);
        Assert.Equal(200, vertices[0].Y, 6);
        Assert.Equal(-3000, vertices[1].X, 6);
        Assert.Equal(-0.5, bulges[0], 12);
    }

    [Fact]
    public void TryGetPlanVertices_TiltedNormal_NotInPlan()
    {
        Polyline2D poly = Polyline(new Vector3(1, 0, 1), new Polyline2DVertex(0, 0), new Polyline2DVertex(100, 0));

        Assert.False(DxfPlanCoordinates.TryGetPlanVertices(poly, out List<Vector2> vertices, out _));
        Assert.Empty(vertices);
        Assert.False(DxfPlanCoordinates.IsInPlan(new Vector3(0, 1, 0)));
        Assert.True(DxfPlanCoordinates.IsInPlan(new Vector3(0, 0, -2)));
    }

    [Fact]
    public void ColumnReader_MirroredPolyline_ReadAtWorldPosition()
    {
        var doc = new DxfDocument();
        doc.Layers.Add(new Layer("COLUMN"));
        // Seen from above this is the 400 × 400 square from X = -5400 to -5000.
        Polyline2D poly = Polyline(Down,
            new Polyline2DVertex(5000, 0), new Polyline2DVertex(5400, 0),
            new Polyline2DVertex(5400, 400), new Polyline2DVertex(5000, 400));
        poly.Layer = doc.Layers["COLUMN"];
        doc.Entities.Add(poly);

        ColumnModel column = Assert.Single(new DxfColumnReader().ReadColumns(RoundTrip(doc)));

        Assert.Equal(-5200, column.Centroid.X, 3);
        Assert.Equal(200, column.Centroid.Y, 3);
    }

    [Fact]
    public void ColumnReader_CircleNormalDown_CenterKept()
    {
        var doc = new DxfDocument();
        doc.Layers.Add(new Layer("COLUMN"));
        doc.Entities.Add(new Circle(new Vector3(3000, 1000, 0), 200) { Normal = Down, Layer = doc.Layers["COLUMN"] });

        ColumnModel column = Assert.Single(new DxfColumnReader().ReadColumns(RoundTrip(doc)));

        Assert.Equal(3000, column.Centroid.X, 3);
        Assert.Equal(1000, column.Centroid.Y, 3);
    }

    [Fact]
    public void FloorReader_MirroredPolylineWithArc_ArcBulgesOutward()
    {
        var doc = new DxfDocument();
        doc.Layers.Add(new Layer("FLOOR-STRUCTURAL-15"));
        // In its own coordinates: a 2000 × 1000 rectangle with a half circle on top (bulge 1 from
        // (2000, 1000) to (0, 1000)). Seen from above it is the same shape at X = -2000..0.
        Polyline2D poly = Polyline(Down,
            new Polyline2DVertex(0, 0), new Polyline2DVertex(2000, 0),
            new Polyline2DVertex(2000, 1000, 1.0), new Polyline2DVertex(0, 1000));
        poly.Layer = doc.Layers["FLOOR-STRUCTURAL-15"];
        doc.Entities.Add(poly);

        DxfFloorReadResult result = new DxfFloorReader().Read(RoundTrip(doc));

        FloorLoop outer = Assert.Single(result.Slabs).Boundary.Outer;
        Assert.Equal(-1000, outer.Centroid.X, 1);
        Assert.True(outer.Contains(new Vector2(-1000, 1900)));
        Assert.False(outer.Contains(new Vector2(1000, 500)));
        Assert.Equal(-1.0, outer.Bulges[2], 12);
    }

    [Fact]
    public void FloorReader_TiltedPolyline_Warning()
    {
        var doc = new DxfDocument();
        doc.Layers.Add(new Layer("FLOOR-STRUCTURAL-15"));
        Polyline2D poly = Polyline(new Vector3(0, 1, 0),
            new Polyline2DVertex(0, 0), new Polyline2DVertex(1000, 0),
            new Polyline2DVertex(1000, 1000), new Polyline2DVertex(0, 1000));
        poly.Layer = doc.Layers["FLOOR-STRUCTURAL-15"];
        doc.Entities.Add(poly);

        DxfFloorReadResult result = new DxfFloorReader().Read(doc);

        Assert.Empty(result.Slabs);
        Assert.Equal(FloorIssueCode.NotInPlan, Assert.Single(result.Issues).Code);
    }

    [Fact]
    public void GeometryReader_LineWithNormalDown_EndPointsAreWorld()
    {
        var doc = new DxfDocument();
        doc.Layers.Add(new Layer("WALL-20"));
        doc.Entities.Add(new Line(new Vector3(1000, 0, 0), new Vector3(4000, 0, 0)) { Normal = Down, Layer = doc.Layers["WALL-20"] });

        DxfLineModel line = Assert.Single(new DxfGeometryReader().ReadLines(RoundTrip(doc)));

        Assert.Equal(1000, line.Geometry.Start.X, 6);
        Assert.Equal(4000, line.Geometry.End.X, 6);
    }
}
