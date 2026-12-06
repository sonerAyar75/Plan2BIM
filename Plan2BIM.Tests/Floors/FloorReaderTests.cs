using Plan2BIM.Core.Floors;
using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using netDxf.Entities;
using netDxf.Tables;
using netDxf;

namespace Plan2BIM.Tests.Floors;

/// <summary>Reading slabs and finishes from floor layers.</summary>
public sealed class FloorReaderTests
{
    private static Polyline2D Rectangle(DxfDocument doc, string layer, double x, double y, double w, double h, bool closed = true)
    {
        if (!doc.Layers.Contains(layer))
            doc.Layers.Add(new Layer(layer));

        var poly = new Polyline2D(new netDxf.Vector2[]
        {
            new netDxf.Vector2(x, y), new netDxf.Vector2(x + w, y), new netDxf.Vector2(x + w, y + h), new netDxf.Vector2(x, y + h)
        }, closed)
        {
            Layer = doc.Layers[layer]
        };
        doc.Entities.Add(poly);
        return poly;
    }

    [Fact]
    public void Read_SlabAndFinish_ByLayer()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 8000);
        Rectangle(doc, "FLOOR-FINISH-CARPET-2", 100, 100, 4000, 3000);
        Rectangle(doc, "WALL-20", 0, 0, 500, 500);

        FloorReadResult result = new FloorReader().Read(doc);

        SlabModel slab = Assert.Single(result.Slabs);
        Assert.Equal("S001", slab.Id);
        Assert.Equal(150, slab.ThicknessMm);
        Assert.Equal(80_000_000, slab.Boundary.Area, 3);

        FloorFinishModel finish = Assert.Single(result.Finishes);
        Assert.Equal("F001", finish.Id);
        Assert.Equal("CARPET", finish.Code);
        Assert.Equal(20, finish.FinishThicknessMm);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public void Read_TextsOnFinishLayers_AreRoomLabels_SeparationLinesRead()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 8000);
        foreach (string name in new[] { "FLOOR-FINISH-CARPET-2", "FLOOR-STRUCTURAL-15", "ROOM-SEPARATION", "NOTES" })
        {
            if (!doc.Layers.Contains(name))
                doc.Layers.Add(new Layer(name));
        }

        doc.Entities.Add(new Text("Living room", new netDxf.Vector2(2000, 2000), 250) { Layer = doc.Layers["FLOOR-FINISH-CARPET-2"] });
        doc.Entities.Add(new MText("Bed\\Proom 1", new netDxf.Vector2(6000, 2000), 250) { Layer = doc.Layers["FLOOR-FINISH-CARPET-2"] });
        doc.Entities.Add(new Text("Slab note", new netDxf.Vector2(100, 100), 250) { Layer = doc.Layers["FLOOR-STRUCTURAL-15"] });
        doc.Entities.Add(new Text("Not a label", new netDxf.Vector2(100, 100), 250) { Layer = doc.Layers["NOTES"] });
        doc.Entities.Add(new Line(new netDxf.Vector2(5000, 0), new netDxf.Vector2(5000, 4000)) { Layer = doc.Layers["ROOM-SEPARATION"] });
        doc.Entities.Add(new Polyline2D(new netDxf.Vector2[] { new netDxf.Vector2(0, 4000), new netDxf.Vector2(2500, 4000), new netDxf.Vector2(5000, 4000) })
        {
            Layer = doc.Layers["ROOM-SEPARATION"]
        });

        FloorReadResult result = new FloorReader().Read(doc);

        Assert.Empty(result.Issues);
        Assert.Equal(2, result.Labels.Count);
        RoomFinishLabel living = result.Labels.Single(l => l.RoomName == "Living room");
        Assert.Equal(("CARPET", 20.0), (living.Code, living.FinishThicknessMm));
        Assert.Equal(new Vector2(2000, 2000), living.PositionMm);
        Assert.Contains(result.Labels, l => l.RoomName == "Bed room 1");
        Assert.Equal(new[] { 4000.0, 2500, 2500 }, result.Separations.Select(s => Math.Round(s.LengthMm, 6)));
    }

    [Fact]
    public void Read_InnerOutlineOnSameLayer_IsHole_IslandInHoleIsFloor()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 10000);
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 2000, 2000, 4000, 4000);
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 3000, 3000, 1000, 1000);

        FloorReadResult result = new FloorReader().Read(doc);

        Assert.Equal(2, result.Slabs.Count);
        SlabModel outer = result.Slabs.Single(s => s.Boundary.Outer.Area > 50_000_000);
        Assert.Single(outer.Boundary.Holes);
        Assert.Contains(result.Slabs, s => Math.Abs(s.Boundary.Outer.Area - 1_000_000) < 1 && s.Boundary.Holes.Count == 0);
    }

    [Fact]
    public void Read_InnerOutlineOnOtherLayer_IsNotHole()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 10000);
        Rectangle(doc, "FLOOR-STRUCTURAL-20", 2000, 2000, 4000, 4000);

        FloorReadResult result = new FloorReader().Read(doc);

        Assert.Equal(2, result.Slabs.Count);
        Assert.All(result.Slabs, s => Assert.Empty(s.Boundary.Holes));
    }

    [Fact]
    public void Read_CircleOnSlabLayer_IsRoundHole()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 10000);
        doc.Entities.Add(new Circle(new Vector3(5000, 5000, 0), 300) { Layer = doc.Layers["FLOOR-STRUCTURAL-15"] });

        SlabModel slab = Assert.Single(new FloorReader().Read(doc).Slabs);

        FloorLoop hole = Assert.Single(slab.Boundary.Holes);
        Assert.True(hole.HasArcs);
    }

    [Fact]
    public void Read_OpenPolyline_Warning()
    {
        var doc = new DxfDocument();
        Polyline2D open = Rectangle(doc, "FLOOR-FINISH-CERAMIC-1", 0, 0, 3000, 3000, closed: false);

        FloorReadResult result = new FloorReader().Read(doc);

        Assert.Empty(result.Finishes);
        FloorIssue issue = Assert.Single(result.Issues);
        Assert.Equal(FloorIssueCode.NotClosed, issue.Code);
        Assert.Equal(FloorIssueSeverity.Warning, issue.Severity);
        Assert.Equal(open.Handle, issue.Handle);
    }

    [Fact]
    public void Read_UnreadableLayer_OneErrorPerLayer()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-15", 0, 0, 3000, 3000);
        Rectangle(doc, "FLOOR-15", 5000, 0, 3000, 3000);

        FloorReadResult result = new FloorReader().Read(doc);

        Assert.Empty(result.Slabs);
        FloorIssue issue = Assert.Single(result.Issues);
        Assert.Equal(FloorIssueCode.InvalidLayerName, issue.Code);
        Assert.Equal(FloorIssueSeverity.Error, issue.Severity);
    }

    [Fact]
    public void Read_PolylineWithBulge_KeepsArc()
    {
        var doc = new DxfDocument();
        doc.Layers.Add(new Layer("FLOOR-STRUCTURAL-15"));
        doc.Entities.Add(new Polyline2D(new Polyline2DVertex[]
        {
            new Polyline2DVertex(0, 0), new Polyline2DVertex(2000, 0),
            new Polyline2DVertex(2000, 1000, 1.0), new Polyline2DVertex(0, 1000)
        }, isClosed: true)
        {
            Layer = doc.Layers["FLOOR-STRUCTURAL-15"]
        });

        SlabModel slab = Assert.Single(new FloorReader().Read(doc).Slabs);

        Assert.True(slab.Boundary.Outer.HasArcs);
        Assert.Equal(1.0, slab.Boundary.Outer.Bulges[2]);
    }

    private static Polyline2D Polyline(DxfDocument doc, string layer, params Vector2[] points)
    {
        if (!doc.Layers.Contains(layer))
            doc.Layers.Add(new Layer(layer));

        var poly = new Polyline2D(points.Select(p => new netDxf.Vector2(p.X, p.Y)), isClosed: true) { Layer = doc.Layers[layer] };
        doc.Entities.Add(poly);
        return poly;
    }

    [Fact]
    public void Read_FigureEight_SelfIntersectingError()
    {
        var doc = new DxfDocument();
        Polyline2D bowTie = Polyline(doc, "FLOOR-STRUCTURAL-15",
            new Vector2(0, 0), new Vector2(2000, 2000), new Vector2(2000, 0), new Vector2(0, 2000));

        FloorReadResult result = new FloorReader().Read(doc);

        Assert.Empty(result.Slabs);
        FloorIssue issue = Assert.Single(result.Issues);
        Assert.Equal(FloorIssueCode.SelfIntersecting, issue.Code);
        Assert.Equal(FloorIssueSeverity.Error, issue.Severity);
        Assert.Equal(bowTie.Handle, issue.Handle);
    }

    [Fact]
    public void Read_OutlinePinchedAtOnePoint_SelfIntersectingError()
    {
        var doc = new DxfDocument();
        // Two squares meeting at (1000, 1000), drawn as one polyline through that point twice.
        Polyline(doc, "FLOOR-FINISH-CARPET-2",
            new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(2000, 1000),
            new Vector2(2000, 2000), new Vector2(1000, 2000), new Vector2(1000, 1000), new Vector2(0, 1000));

        FloorReadResult result = new FloorReader().Read(doc);

        Assert.Empty(result.Finishes);
        Assert.Equal(FloorIssueCode.SelfIntersecting, Assert.Single(result.Issues).Code);
    }

    [Fact]
    public void Read_HoleTouchingOutline_WarningSlabKept()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 10000);
        Polyline2D hole = Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 4000, 2000, 2000);

        FloorReadResult result = new FloorReader().Read(doc);

        SlabModel slab = Assert.Single(result.Slabs);
        Assert.Single(slab.Boundary.Holes);
        FloorIssue issue = Assert.Single(result.Issues);
        Assert.Equal(FloorIssueCode.HoleTouchesOutline, issue.Code);
        Assert.Equal(FloorIssueSeverity.Warning, issue.Severity);
        Assert.Equal(hole.Handle, issue.Handle);
    }

    [Fact]
    public void Read_HolesTouchingEachOther_BothWarned()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 10000);
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 2000, 2000, 1000, 1000);
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 3000, 2000, 1000, 1000);
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 6000, 6000, 1000, 1000);

        FloorReadResult result = new FloorReader().Read(doc);

        Assert.Equal(3, Assert.Single(result.Slabs).Boundary.Holes.Count);
        Assert.Equal(2, result.Issues.Count(i => i.Code == FloorIssueCode.HoleTouchesOutline));
    }

    [Fact]
    public void Read_ClosedPolylineWithoutArea_NoAreaWarning()
    {
        var doc = new DxfDocument();
        Polyline(doc, "FLOOR-STRUCTURAL-15", new Vector2(0, 0), new Vector2(1000, 0), new Vector2(2000, 0));

        FloorReadResult result = new FloorReader().Read(doc);

        Assert.Empty(result.Slabs);
        FloorIssue issue = Assert.Single(result.Issues);
        Assert.Equal(FloorIssueCode.NoArea, issue.Code);
        Assert.Contains("no area", issue.Message);
    }

    [Fact]
    public void Read_RepeatedVertex_ReadWithoutIssues()
    {
        var doc = new DxfDocument();
        Polyline(doc, "FLOOR-STRUCTURAL-15",
            new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000));

        FloorReadResult result = new FloorReader().Read(doc);

        Assert.Equal(4, Assert.Single(result.Slabs).Boundary.Outer.Vertices.Count);
        Assert.Empty(result.Issues);
    }
}
