using Plan2BIM.Core.Pipeline;
using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.InMemory;
using netDxf;
using netDxf.Entities;
using netDxf.Tables;

namespace Plan2BIM.Tests.Floors;

/// <summary>
/// Sloped areas on <c>FLOOR-SLOPE</c>: a shower 2000 x 1100 with a linear drain along its far wall,
/// as in the bathroom of the template.
/// </summary>
public sealed class FloorSlopeTests
{
    private const string Slope = "FLOOR-SLOPE";

    private static FloorLoop Loop(double x, double y, double w, double h) => new(new[]
    {
        new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h)
    });

    private static readonly FloorSlopeOutline Shower = new("HA", Slope, Loop(13050, 10700, 2000, 1100));
    private static readonly FloorSlopeOutline Drain = new("HD", Slope, Loop(13250, 11500, 1600, 150));

    private static LevelMark Mark(double x, double y, string text)
    {
        Assert.True(LevelMarkParser.TryParse(text, out double mm));
        return new LevelMark("L", "FLOOR-LEVEL", "HL" + x, new Vector2(x, y), mm, text);
    }

    private static readonly LevelMark[] Storey = { Mark(10000, 10000, "±0.00"), Mark(10100, 10000, "±0.00") };

    private static IReadOnlyList<FloorSlopePlan> Plan(IReadOnlyList<FloorSlopeOutline> outlines, IReadOnlyList<FloorSlopeLine> lines,
        IEnumerable<LevelMark> marks, List<FloorIssue> issues) =>
        FloorSlopePlanner.Plan(outlines, lines, Array.Empty<RoomFinishLabel>(), marks.ToList(), 0, issues);

    [Fact]
    public void Read_SlopeLayer_OutlinesCirclesAndLines()
    {
        var doc = new DxfDocument();
        var layer = new Layer(Slope);
        doc.Entities.Add(new Polyline2D(new netDxf.Vector2[] { new netDxf.Vector2(0, 0), new netDxf.Vector2(2000, 0), new netDxf.Vector2(2000, 1000), new netDxf.Vector2(0, 1000) }, true) { Layer = layer });
        doc.Entities.Add(new Circle(new netDxf.Vector2(1000, 500), 50) { Layer = layer });
        doc.Entities.Add(new Line(new netDxf.Vector2(0, 0), new netDxf.Vector2(1000, 500)) { Layer = layer });
        doc.Entities.Add(new Polyline2D(new netDxf.Vector2[] { new netDxf.Vector2(2000, 0), new netDxf.Vector2(1000, 500), new netDxf.Vector2(2000, 1000) }, false) { Layer = layer });

        FloorReadResult read = new FloorReader().Read(doc);

        Assert.Equal(2, read.Slopes.Count);
        Assert.Equal(new Vector2(1000, 500), Assert.Single(read.Slopes, s => s.Center is not null).Center);
        Assert.Equal(3, read.SlopeLines.Count);
        Assert.Empty(read.Issues);
    }

    [Fact]
    public void Plan_ShowerWithLinearDrain_CreasesFromTheCorners_DrainLevel_EdgesFromTheRoom()
    {
        var issues = new List<FloorIssue>();
        FloorSlopePlan plan = Assert.Single(Plan(new[] { Shower, Drain }, Array.Empty<FloorSlopeLine>(),
            Storey.Append(Mark(13940, 11564, "-0.01")), issues));

        Assert.Equal((-10.0, (double?)null), (plan.DrainOffsetMm, plan.EdgeOffsetMm));
        Assert.Equal(4, plan.Creases.Count);
        Assert.Contains((new Vector2(13050, 10700), new Vector2(13250, 11500)), plan.Creases);
        Assert.Equal(4, plan.DrainPoints.Count);
        Assert.Empty(issues);

        double[] slopes = plan.SlopesPercent(10).Select(s => Math.Round(s, 2)).ToArray();
        Assert.Equal(1.21, slopes.Min());   // the long creases from the room side
        Assert.Equal(4.0, slopes.Max());    // the short ones at the wall
    }

    [Fact]
    public void Plan_DrawnCreases_AreUsed_CrossingOnesAreAnError()
    {
        var issues = new List<FloorIssue>();
        FloorSlopeLine[] drawn =
        {
            new("L1", new Vector2(13050, 10700), new Vector2(13250, 11500)),
            new("L2", new Vector2(15050, 10700), new Vector2(14850, 11500)),
            new("L3", new Vector2(13250, 11500), new Vector2(14850, 11500))   // along the drain: no crease
        };
        FloorSlopePlan plan = Assert.Single(Plan(new[] { Shower, Drain }, drawn, Storey.Append(Mark(13940, 11564, "-0.01")), issues));
        Assert.Equal(2, plan.Creases.Count);
        Assert.Empty(issues);

        FloorSlopeLine[] crossing =
        {
            new("L1", new Vector2(13050, 10700), new Vector2(14850, 11500)),
            new("L2", new Vector2(15050, 10700), new Vector2(13250, 11500))
        };
        Assert.Empty(Plan(new[] { Shower, Drain }, crossing, Storey.Append(Mark(13940, 11564, "-0.01")), issues));
        Assert.Contains(issues, i => i.Code == FloorIssueCode.SlopeLinesCross);
    }

    [Fact]
    public void Plan_NoDrainOrNoDrainLevel_StaysFlatWithAWarning()
    {
        var issues = new List<FloorIssue>();
        Assert.Empty(Plan(new[] { Shower }, Array.Empty<FloorSlopeLine>(), Storey, issues));
        Assert.Contains(issues, i => i.Code == FloorIssueCode.SlopeWithoutDrain);

        Assert.Empty(Plan(new[] { Shower, Drain }, Array.Empty<FloorSlopeLine>(), Storey, issues));
        Assert.Contains(issues, i => i.Code == FloorIssueCode.DrainWithoutLevel);
    }

    [Fact]
    public void Import_ShowerInABathroom_OwnSlopedFloor_RoomCutAround()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 12000, 7000, 4000, 6000);
        Rectangle(doc, Slope, 13050, 10700, 2000, 1100);
        Rectangle(doc, Slope, 13250, 11500, 1600, 150);
        Text(doc, "FLOOR-FINISH-CERAMIC-ANTISLIP-1", "Bathroom", 13191, 9573);
        Text(doc, "FLOOR-LEVEL", "±0.00", 13881, 10242);
        Text(doc, "FLOOR-LEVEL", "±0.00", 13981, 10242);
        Text(doc, "FLOOR-LEVEL", "-0.01", 13940, 11564);
        AnalyzedDrawing drawing = Analyze(doc);

        var rooms = new InMemoryRoomHost(new[] { new RoomOutline("B", new FloorBoundary(Loop(13050, 7550, 2000, 4250)), "B1", "Bathroom") });
        var model = new InMemoryBuildingModel();
        var module = new FloorImportModule(
            new BuildingModelService(new InMemoryWallCreator(model), floorCreator: new InMemoryFloorCreator(model)),
            rooms: rooms);

        module.Plan(new ImportPlanContext(drawing, new ImportSessionOptions(baseLevelName: "Level 1"),
            new ExistingElementMatcher(ExistingElements.Empty), new[] { ImportCategories.FloorFinishes.Key },
            skipExisting: true, new ImportBag()), new ImportBag());
        ImportModuleResult result = module.Create(new ImportBag());

        Dictionary<string, FloorCreationRequest> floors = model.Floors.ToDictionary(f => f.Request.Id, f => f.Request);
        FloorCreationRequest bath = floors["RF-B"];
        Assert.Equal(2000 * 1100, bath.Boundary.Holes.Single().Area, 0);   // the shower is cut out

        FloorCreationRequest shower = floors.Values.Single(f => f.Id.StartsWith("SL-", StringComparison.Ordinal));
        Assert.Equal(("CERAMIC-ANTISLIP", 70.0, true, "B1 Bathroom - Slope"),
            (shower.Type.FinishCode, shower.TopOffsetMm, shower.Type.IsSloped, shower.Comment));
        Assert.Equal(60, shower.Type.ThicknessOf(FloorTypeLayerRole.Screed), 6);
        FloorShape shape = shower.Shape!;
        Assert.Equal((4, 10.0, 8), (shape.LowPoints.Count, shape.FallMm, shape.SplitLines.Count));   // 4 creases, 4 drain edges

        ImportReportSection section = Assert.Single(result.Sections, s => s.Title == "Sloped floors");
        Assert.Contains(section.Lines, l => l.Contains("edges ±0.00, drain -0.01, slope 1.2–4 %, screed 6 → 5 cm"));
        Assert.Contains(result.Sections, s => s.Title == "Sloped floor warnings" && s.Lines.Any(l => l.Contains(nameof(FloorIssueCode.SlopeOutOfRange))));
        Assert.DoesNotContain(result.Sections, s => s.IsError);
    }

    private static void Rectangle(DxfDocument doc, string layer, double x, double y, double w, double h)
    {
        if (!doc.Layers.Contains(layer))
            doc.Layers.Add(new Layer(layer));
        doc.Entities.Add(new Polyline2D(new netDxf.Vector2[]
        {
            new netDxf.Vector2(x, y), new netDxf.Vector2(x + w, y), new netDxf.Vector2(x + w, y + h), new netDxf.Vector2(x, y + h)
        }, true) { Layer = doc.Layers[layer] });
    }

    private static void Text(DxfDocument doc, string layer, string value, double x, double y)
    {
        if (!doc.Layers.Contains(layer))
            doc.Layers.Add(new Layer(layer));
        doc.Entities.Add(new Text(value, new netDxf.Vector2(x, y), 100) { Layer = doc.Layers[layer] });
    }

    private static AnalyzedDrawing Analyze(DxfDocument doc)
    {
        string path = Path.Combine(Path.GetTempPath(), $"Plan2BIM-slope-{Guid.NewGuid():N}.dxf");
        doc.Save(path);
        try
        {
            return new CenterLinePipeline().AnalyzeDrawing(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
