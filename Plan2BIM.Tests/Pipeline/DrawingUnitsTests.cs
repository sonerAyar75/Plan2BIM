using netDxf;
using netDxf.Entities;
using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Walls;
using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using DxfUnits = netDxf.Units.DrawingUnits;

namespace Plan2BIM.Tests.Pipeline;

/// <summary>
/// Drawing units: the sources give the unit the file declares, <see cref="DrawingUnitResolver"/>
/// measures the real one from the wall thicknesses, and the pipeline scales the drawing to
/// millimetres before it is read, so a drawing in centimetres gives the same walls as one in
/// millimetres.
/// </summary>
public sealed class DrawingUnitsTests
{
    private const string Wall = "WALL-20";

    /// <summary>
    /// A 5 × 4 m room with 20 cm walls: the outer and the inner face rectangles on <c>WALL-20</c>,
    /// drawn in <paramref name="mmPerUnit"/>, declaring <paramref name="declared"/>.
    /// </summary>
    private static DxfDocument Room(double mmPerUnit, DxfUnits declared)
    {
        var doc = new DxfDocument();
        doc.DrawingVariables.InsUnits = declared;
        var layer = new netDxf.Tables.Layer(Wall);
        AddRectangle(doc, layer, 0, 0, 5000, 4000, mmPerUnit);
        AddRectangle(doc, layer, 200, 200, 4800, 3800, mmPerUnit);
        return doc;
    }

    private static void AddRectangle(DxfDocument doc, netDxf.Tables.Layer layer, double x0, double y0, double x1, double y1, double mmPerUnit)
    {
        double s = 1 / mmPerUnit;
        var corners = new[] { (x0, y0), (x1, y0), (x1, y1), (x0, y1) };
        for (int i = 0; i < 4; i++)
        {
            var (ax, ay) = corners[i];
            var (bx, by) = corners[(i + 1) % 4];
            doc.Entities.Add(new Line(new netDxf.Vector2(ax * s, ay * s), new netDxf.Vector2(bx * s, by * s)) { Layer = layer });
        }
    }

    private static readonly DrawingUnitResolver Resolver = new(new WallLayerRule());

    [Fact]
    public void Sources_GiveTheUnitTheFileDeclares()
    {
        Assert.Equal(DrawingUnit.Centimetres, Room(10, DxfUnits.Centimeters).ToPlan().Unit);
        Assert.Equal(DrawingUnit.Metres, Room(1000, DxfUnits.Meters).ToPlan().Unit);
        Assert.Equal(DrawingUnit.Unknown, Room(1, DxfUnits.Unitless).ToPlan().Unit);
    }

    [Theory]
    [InlineData("Millimeter", DrawingUnit.Millimetres)]
    [InlineData("centimetres", DrawingUnit.Centimetres)]
    [InlineData("Meters", DrawingUnit.Metres)]
    [InlineData("Decimeters", DrawingUnit.Decimetres)]
    [InlineData("Inches", DrawingUnit.Inches)]
    [InlineData("Feet", DrawingUnit.Feet)]
    [InlineData("Unitless", DrawingUnit.Unknown)]
    [InlineData("Microinches", DrawingUnit.Unknown)]
    [InlineData(null, DrawingUnit.Unknown)]
    public void Parse_ReadsUnitNames(string? name, DrawingUnit expected) =>
        Assert.Equal(expected, DrawingUnits.Parse(name));

    [Fact]
    public void InMillimetres_ScalesEveryKindOfEntity_BulgesAndAttributesStay()
    {
        var block = new DrawingBlock("door", new Vector2(0, 0), Array.Empty<DrawingEntity>());
        var drawing = new PlanDrawing(new DrawingEntity[]
        {
            new DrawingLine("1", "L", PlanFacing.Up, new Vector2(1, 2), new Vector2(3, 4)),
            new DrawingArc("2", "L", PlanFacing.Up, new Arc2D(new Vector2(1, 1), 2, 0.5, 1.0)),
            new DrawingCircle("3", "L", PlanFacing.Up, new Vector2(2, 0), 3),
            new DrawingPolyline("4", "L", PlanFacing.Up, new[] { new DrawingVertex(new Vector2(1, 0), 0.4), new DrawingVertex(new Vector2(0, 1)) }, false),
            new DrawingText("5", "L", PlanFacing.Up, new Vector2(5, 6), "+0.30"),
            new DrawingBlockReference("6", "L", PlanFacing.Up, "door", new Vector2(7, 8), 90, 1, -1,
                new[] { new DrawingAttribute("HEIGHT", "2100") }, block)
        }, unit: DrawingUnit.Centimetres);

        PlanDrawing mm = drawing.InMillimetres(DrawingUnit.Centimetres);

        Assert.Equal(DrawingUnit.Millimetres, mm.Unit);
        var line = (DrawingLine)mm.Entities[0];
        Assert.Equal(new Vector2(10, 20), line.Start);
        Assert.Equal(new Vector2(30, 40), line.End);
        var arc = (DrawingArc)mm.Entities[1];
        Assert.Equal(new Vector2(10, 10), arc.Arc.Center);
        Assert.Equal(20, arc.Arc.Radius);
        Assert.Equal(0.5, arc.Arc.StartAngle);
        Assert.Equal(1.0, arc.Arc.SweepAngle);
        Assert.Equal(30, ((DrawingCircle)mm.Entities[2]).Radius);
        var polyline = (DrawingPolyline)mm.Entities[3];
        Assert.Equal(new Vector2(10, 0), polyline.Vertices[0].Position);
        Assert.Equal(0.4, polyline.Vertices[0].Bulge);
        Assert.Equal(new Vector2(50, 60), ((DrawingText)mm.Entities[4]).Position);
        var insert = (DrawingBlockReference)mm.Entities[5];
        Assert.Equal(new Vector2(70, 80), insert.Position);
        Assert.Equal(10, insert.ScaleX);
        Assert.Equal(-10, insert.ScaleY);
        Assert.Equal("2100", insert.Attributes[0].Value);
        // Block point (1, 2): scaled (10, -20), turned 90° (20, 10), moved to the insertion point.
        Assert.Equal(new Vector2(90, 90), insert.ToWorld(new Vector2(1, 2)));
    }

    [Fact]
    public void Resolve_WallsInCentimetres_FileSaysMillimetres_MeasuredWinsWithAWarning()
    {
        DrawingUnitResolution units = Resolver.Resolve(Room(10, DxfUnits.Millimeters).ToPlan());

        Assert.Equal(DrawingUnit.Centimetres, units.Unit);
        Assert.Equal(DrawingUnitSource.Measured, units.Source);
        Assert.Equal(DrawingUnit.Millimetres, units.FileUnit);
        Assert.Contains("declares millimetres", units.Warning);
        Assert.Equal("Units: centimetres (from the wall thicknesses; the file says millimetres), scaled ×10 to millimetres", units.Describe());
    }

    [Theory]
    [InlineData(1.0, DrawingUnit.Millimetres)]
    [InlineData(10.0, DrawingUnit.Centimetres)]
    [InlineData(1000.0, DrawingUnit.Metres)]
    [InlineData(25.4, DrawingUnit.Inches)]
    public void Measure_TellsTheUnitFromTheWallThickness(double mmPerUnit, DrawingUnit expected) =>
        Assert.Equal(expected, Resolver.Measure(Room(mmPerUnit, DxfUnits.Unitless).ToPlan()));

    [Fact]
    public void Resolve_InMillimetres_AgreesSilently()
    {
        DrawingUnitResolution units = Resolver.Resolve(Room(1, DxfUnits.Millimeters).ToPlan());

        Assert.Equal(DrawingUnit.Millimetres, units.Unit);
        Assert.Equal(DrawingUnitSource.Measured, units.Source);
        Assert.Null(units.Warning);
        Assert.Equal("Units: millimetres (from the wall thicknesses)", units.Describe());
    }

    [Fact]
    public void Resolve_NoWalls_TakesTheFileUnit_ElseAssumesMillimetres()
    {
        var empty = new DxfDocument();
        empty.DrawingVariables.InsUnits = DxfUnits.Meters;
        DrawingUnitResolution file = Resolver.Resolve(empty.ToPlan());
        Assert.Equal(DrawingUnit.Metres, file.Unit);
        Assert.Equal(DrawingUnitSource.File, file.Source);

        empty.DrawingVariables.InsUnits = DxfUnits.Unitless;
        DrawingUnitResolution assumed = Resolver.Resolve(empty.ToPlan());
        Assert.Equal(DrawingUnit.Millimetres, assumed.Unit);
        Assert.Equal(DrawingUnitSource.Assumed, assumed.Source);
    }

    [Fact]
    public void Resolve_ChosenUnit_WinsOverTheWalls_WithAWarning()
    {
        DrawingUnitResolution units = Resolver.Resolve(Room(1, DxfUnits.Millimeters).ToPlan(), DrawingUnit.Centimetres);

        Assert.Equal(DrawingUnit.Centimetres, units.Unit);
        Assert.Equal(DrawingUnitSource.Chosen, units.Source);
        Assert.Contains("match millimetres", units.Warning);
    }

    /// <summary>The same room drawn in millimetres and in centimetres (declared wrongly as millimetres) gives the same walls.</summary>
    [Fact]
    public void Pipeline_RoomInCentimetres_GivesTheWallsOfTheRoomInMillimetres()
    {
        CenterLinePipeline.Result mm = new CenterLinePipeline().AnalyzeDrawing("mm.dxf", Room(1, DxfUnits.Millimeters).ToPlan()).Analysis;
        AnalyzedDrawing cmDrawing = new CenterLinePipeline().AnalyzeDrawing("cm.dxf", Room(10, DxfUnits.Millimeters).ToPlan());
        CenterLinePipeline.Result cm = cmDrawing.Analysis;

        Assert.Equal(DrawingUnit.Centimetres, cm.Units.Unit);
        Assert.Equal(DrawingUnit.Millimetres, cmDrawing.Plan.Unit);
        Assert.Equal(4, mm.WallSolidCount);
        Assert.Equal(mm.WallSolidCount, cm.WallSolidCount);
        Assert.Equal(
            mm.CenterLines.Select(l => Math.Round(l.Length, 6)).OrderBy(l => l),
            cm.CenterLines.Select(l => Math.Round(l.Length, 6)).OrderBy(l => l));
        Assert.All(cm.WallSolids, s => Assert.Equal(200, s.ThicknessMm, 6));
    }

    /// <summary>The user's choice reaches the pipeline: a room in millimetres read as centimetres is ten times larger.</summary>
    [Fact]
    public void Pipeline_ChosenUnit_ScalesTheDrawing()
    {
        CenterLinePipeline.Result result = new CenterLinePipeline { Unit = DrawingUnit.Centimetres }
            .AnalyzeDrawing("mm.dxf", Room(1, DxfUnits.Millimeters).ToPlan()).Analysis;

        Assert.Equal(DrawingUnitSource.Chosen, result.Units.Source);
        Assert.Equal(0, result.WallSolidCount);   // faces 2000 mm apart: no WALL-20 pair
    }

    /// <summary>The samples are drawn in millimetres, and the walls say so.</summary>
    [Fact]
    public void Template_IsMeasuredInMillimetres()
    {
        CenterLinePipeline.Result result = new CenterLinePipeline()
            .AnalyzeDrawing(Path.Combine(AppContext.BaseDirectory, "TestData", "Sample.dxf")).Analysis;

        Assert.Equal(DrawingUnit.Millimetres, result.Units.Unit);
        Assert.Equal(DrawingUnitSource.Measured, result.Units.Source);
    }
}
