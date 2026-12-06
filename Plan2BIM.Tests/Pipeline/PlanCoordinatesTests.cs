using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Floors;
using netDxf.Entities;
using netDxf.Tables;
using netDxf;

namespace Plan2BIM.Tests.Pipeline;

/// <summary>
/// Entities with a −Z normal are read where they appear in the plan: the DXF source turns them into
/// world coordinates seen from above, and the readers read them there.
/// </summary>
public sealed class PlanCoordinatesTests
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
    public void DxfSource_PolylineNormalUp_Unchanged()
    {
        DrawingPolyline poly = Read(Polyline(Vector3.UnitZ, new Polyline2DVertex(1000, 200, 0.5), new Polyline2DVertex(3000, 200)));

        Assert.Equal(PlanFacing.Up, poly.Facing);
        Assert.Equal(1000, poly.Vertices[0].Position.X, 6);
        Assert.Equal(200, poly.Vertices[0].Position.Y, 6);
        Assert.Equal(0.5, poly.Vertices[0].Bulge, 12);
    }

    [Fact]
    public void DxfSource_PolylineNormalDown_MirrorsXAndFlipsBulge()
    {
        DrawingPolyline poly = Read(Polyline(Down, new Polyline2DVertex(1000, 200, 0.5), new Polyline2DVertex(3000, 200)));

        Assert.Equal(PlanFacing.Down, poly.Facing);
        Assert.Equal(-1000, poly.Vertices[0].Position.X, 6);
        Assert.Equal(200, poly.Vertices[0].Position.Y, 6);
        Assert.Equal(-3000, poly.Vertices[1].Position.X, 6);
        Assert.Equal(-0.5, poly.Vertices[0].Bulge, 12);
    }

    [Fact]
    public void DxfSource_TiltedPolyline_NotInPlan()
    {
        DrawingPolyline poly = Read(Polyline(new Vector3(1, 0, 1), new Polyline2DVertex(0, 0), new Polyline2DVertex(100, 0)));

        Assert.False(poly.IsInPlan);
        Assert.Equal(PlanFacing.Tilted, PlanFacings.Of(0, 1, 0));
        Assert.Equal(PlanFacing.Down, PlanFacings.Of(0, 0, -2));
    }

    /// <summary>
    /// An arc drawn from below: netDxf gives its centre in world coordinates, so it stays; its
    /// angles are mirrored (θ → π − θ) and it runs the other way round.
    /// </summary>
    [Fact]
    public void DxfSource_ArcNormalDown_CenterKeptAnglesMirrored()
    {
        var doc = new DxfDocument();
        doc.Layers.Add(new Layer("WALL-20"));
        // In its own coordinates from 0° to 90°: seen from above from 90° to 180°.
        doc.Entities.Add(new Arc(new Vector3(1000, 500, 0), 300, 0, 90) { Normal = Down, Layer = doc.Layers["WALL-20"] });

        DrawingArc arc = Assert.Single(RoundTrip(doc).ToPlan().OfType<DrawingArc>());

        Assert.Equal(1000, arc.Arc.Center.X, 6);
        Assert.Equal(500, arc.Arc.Center.Y, 6);
        Assert.Equal(Math.PI / 2, arc.Arc.StartAngle, 9);
        Assert.Equal(Math.PI / 2, arc.Arc.SweepAngle, 9);
    }

    private static DrawingPolyline Read(Polyline2D polyline)
    {
        var doc = new DxfDocument();
        doc.Entities.Add(polyline);
        return Assert.Single(doc.ToPlan().OfType<DrawingPolyline>());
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

        ColumnModel column = Assert.Single(new ColumnReader().ReadColumns(RoundTrip(doc)));

        Assert.Equal(-5200, column.Centroid.X, 3);
        Assert.Equal(200, column.Centroid.Y, 3);
    }

    [Fact]
    public void ColumnReader_CircleNormalDown_CenterKept()
    {
        var doc = new DxfDocument();
        doc.Layers.Add(new Layer("COLUMN"));
        doc.Entities.Add(new Circle(new Vector3(3000, 1000, 0), 200) { Normal = Down, Layer = doc.Layers["COLUMN"] });

        ColumnModel column = Assert.Single(new ColumnReader().ReadColumns(RoundTrip(doc)));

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

        FloorReadResult result = new FloorReader().Read(RoundTrip(doc));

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

        FloorReadResult result = new FloorReader().Read(doc);

        Assert.Empty(result.Slabs);
        Assert.Equal(FloorIssueCode.NotInPlan, Assert.Single(result.Issues).Code);
    }

    [Fact]
    public void GeometryReader_LineWithNormalDown_EndPointsAreWorld()
    {
        var doc = new DxfDocument();
        doc.Layers.Add(new Layer("WALL-20"));
        doc.Entities.Add(new Line(new Vector3(1000, 0, 0), new Vector3(4000, 0, 0)) { Normal = Down, Layer = doc.Layers["WALL-20"] });

        PlanLineModel line = Assert.Single(new PlanGeometryReader().ReadLines(RoundTrip(doc)));

        Assert.Equal(1000, line.Geometry.Start.X, 6);
        Assert.Equal(4000, line.Geometry.End.X, 6);
    }
}
