using DxfToRevit.Core.Floors;
using netDxf.Entities;
using netDxf.Tables;
using netDxf;

namespace DxfToRevit.Tests.Floors;

/// <summary>Reading slabs and finishes from floor layers.</summary>
public sealed class DxfFloorReaderTests
{
    private static Polyline2D Rectangle(DxfDocument doc, string layer, double x, double y, double w, double h, bool closed = true)
    {
        if (!doc.Layers.Contains(layer))
            doc.Layers.Add(new Layer(layer));

        var poly = new Polyline2D(new[]
        {
            new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h)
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

        DxfFloorReadResult result = new DxfFloorReader().Read(doc);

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
    public void Read_InnerOutlineOnSameLayer_IsHole_IslandInHoleIsFloor()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 10000);
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 2000, 2000, 4000, 4000);
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 3000, 3000, 1000, 1000);

        DxfFloorReadResult result = new DxfFloorReader().Read(doc);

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

        DxfFloorReadResult result = new DxfFloorReader().Read(doc);

        Assert.Equal(2, result.Slabs.Count);
        Assert.All(result.Slabs, s => Assert.Empty(s.Boundary.Holes));
    }

    [Fact]
    public void Read_CircleOnSlabLayer_IsRoundHole()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 10000);
        doc.Entities.Add(new Circle(new Vector3(5000, 5000, 0), 300) { Layer = doc.Layers["FLOOR-STRUCTURAL-15"] });

        SlabModel slab = Assert.Single(new DxfFloorReader().Read(doc).Slabs);

        FloorLoop hole = Assert.Single(slab.Boundary.Holes);
        Assert.True(hole.HasArcs);
    }

    [Fact]
    public void Read_OpenPolyline_Warning()
    {
        var doc = new DxfDocument();
        Polyline2D open = Rectangle(doc, "FLOOR-FINISH-CERAMIC-1", 0, 0, 3000, 3000, closed: false);

        DxfFloorReadResult result = new DxfFloorReader().Read(doc);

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

        DxfFloorReadResult result = new DxfFloorReader().Read(doc);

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
        doc.Entities.Add(new Polyline2D(new[]
        {
            new Polyline2DVertex(0, 0), new Polyline2DVertex(2000, 0),
            new Polyline2DVertex(2000, 1000, 1.0), new Polyline2DVertex(0, 1000)
        }, isClosed: true)
        {
            Layer = doc.Layers["FLOOR-STRUCTURAL-15"]
        });

        SlabModel slab = Assert.Single(new DxfFloorReader().Read(doc).Slabs);

        Assert.True(slab.Boundary.Outer.HasArcs);
        Assert.Equal(1.0, slab.Boundary.Outer.Bulges[2]);
    }
}
