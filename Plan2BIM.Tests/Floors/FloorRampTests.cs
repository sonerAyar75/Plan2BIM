using Plan2BIM.Core.Pipeline;
using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.InMemory;
using Plan2BIM.Tests.Openings;
using netDxf;
using netDxf.Entities;
using netDxf.Tables;

namespace Plan2BIM.Tests.Floors;

/// <summary>
/// Ramps on <c>FLOOR-RAMP</c>: an outline, its running line and a level mark at each end; the body
/// under it a sloping slab, a fill, or nothing when the screed takes up the rise.
/// </summary>
public sealed class FloorRampTests
{
    private const string Ramp = "FLOOR-RAMP";

    private static FloorLoop Loop(double x, double y, double w, double h) => new(new[]
    {
        new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h)
    });

    /// <summary>The template's entrance ramp: 1500 wide, 7000 long, from y -11500 up to -4500.</summary>
    private static readonly FloorSlopeOutline Outline = new("HR", Ramp, Loop(17250, -11500, 1500, 7000));

    private static LevelMark Mark(double x, double y, string text)
    {
        Assert.True(LevelMarkParser.TryParse(text, out double mm));
        return new LevelMark("L", "FLOOR-LEVEL", "HL" + x + y, new Vector2(x, y), mm, text);
    }

    private static readonly LevelMark[] Storey = { Mark(0, 0, "±0.00"), Mark(100, 0, "±0.00") };

    private static IReadOnlyList<FloorRampPlan> Plan(
        FloorSlopeOutline outline, IEnumerable<FloorSlopeLine> lines, IEnumerable<LevelMark> marks, List<FloorIssue> issues,
        params SlabModel[] slabs) =>
        FloorRampPlanner.Plan(new[] { outline }, lines.ToList(), slabs, Array.Empty<FloorFillOutline>(),
            Array.Empty<RoomFinishLabel>(), Storey.Concat(marks).ToList(), 0, issues);

    [Fact]
    public void Read_RampLayer_OutlineAndRunningLine()
    {
        var doc = new DxfDocument();
        var layer = new Layer(Ramp);
        doc.Entities.Add(new Polyline2D(new netDxf.Vector2[] { new netDxf.Vector2(0, 0), new netDxf.Vector2(1500, 0), new netDxf.Vector2(1500, 7000), new netDxf.Vector2(0, 7000) }, true) { Layer = layer });
        doc.Entities.Add(new Line(new netDxf.Vector2(750, 0), new netDxf.Vector2(750, 7000)) { Layer = layer });

        FloorReadResult read = new FloorReader().Read(doc);

        Assert.Single(read.Ramps);
        Assert.Single(read.RampLines);
        Assert.Empty(read.Slopes);
        Assert.Empty(read.Issues);
    }

    [Fact]
    public void Plan_LevelsAtTheLineEnds_EitherWay_SlopeWidthAndBody()
    {
        var body = new SlabModel("S004", "FLOOR-STRUCTURAL-15", "HS", new FloorBoundary(Outline.Loop), 150);
        LevelMark[] marks = { Mark(18200, -11300, "-0.45"), Mark(18200, -4800, "±0.00") };
        foreach (FloorSlopeLine line in new[]
                 {
                     new FloorSlopeLine("L", new Vector2(18000, -11500), new Vector2(18000, -4500)),
                     new FloorSlopeLine("L", new Vector2(18000, -4500), new Vector2(18000, -11500))
                 })
        {
            var issues = new List<FloorIssue>();
            FloorRampPlan ramp = Assert.Single(Plan(Outline, new[] { line }, marks, issues, body));

            Assert.Equal((new Vector2(18000, -11500), new Vector2(18000, -4500)), (ramp.Low, ramp.High));
            Assert.Equal((-450.0, 0.0, 6.43, 1500.0), (ramp.LowOffsetMm, ramp.HighOffsetMm, Math.Round(ramp.SlopePercent, 2), ramp.WidthMm));
            Assert.Same(body, ramp.Body);
            Assert.Equal(-225, ramp.OffsetAt(new Vector2(17250, -8000)), 6);   // half way up
            Assert.Empty(issues);
        }
    }

    [Theory]
    [InlineData(0, FloorIssueCode.RampWithoutLine)]
    [InlineData(2, FloorIssueCode.ExtraRampLine)]
    public void Plan_NotExactlyOneRunningLine_IsAnError(int count, FloorIssueCode code)
    {
        var issues = new List<FloorIssue>();
        IEnumerable<FloorSlopeLine> lines = Enumerable.Range(0, count)
            .Select(i => new FloorSlopeLine("L" + i, new Vector2(17500 + i * 500, -11500), new Vector2(17500 + i * 500, -4500)));

        Assert.Empty(Plan(Outline, lines, new[] { Mark(18200, -11300, "-0.45"), Mark(18200, -4800, "±0.00") }, issues));
        Assert.Contains(issues, i => i.Code == code && i.Severity == FloorIssueSeverity.Error);
    }

    [Fact]
    public void Plan_MissingOrEqualLevels_TooSteep_Narrow()
    {
        var line = new FloorSlopeLine("L", new Vector2(18000, -11500), new Vector2(18000, -4500));
        var issues = new List<FloorIssue>();

        Assert.Empty(Plan(Outline, new[] { line }, new[] { Mark(18200, -11300, "-0.45") }, issues));
        Assert.Contains(issues, i => i.Code == FloorIssueCode.RampWithoutLevels);

        Assert.Empty(Plan(Outline, new[] { line }, new[] { Mark(18200, -11300, "±0.00"), Mark(18200, -4800, "±0.00") }, issues));
        Assert.Contains(issues, i => i.Code == FloorIssueCode.RampFlat);

        issues.Clear();
        Assert.Empty(Plan(Outline, new[] { line }, new[] { Mark(18200, -11300, "-0.90"), Mark(18200, -4800, "±0.00") }, issues));   // 12.9 %
        Assert.Contains(issues, i => i.Code == FloorIssueCode.RampTooSteep && i.Severity == FloorIssueSeverity.Error);

        issues.Clear();
        var narrow = new FloorSlopeOutline("HN", Ramp, Loop(17500, -11500, 1000, 7000));
        Assert.Single(Plan(narrow, new[] { line }, new[] { Mark(18200, -11300, "-0.63"), Mark(18200, -4800, "±0.00") }, issues));   // 9 %
        Assert.Contains(issues, i => i.Code == FloorIssueCode.RampTooSteep && i.Severity == FloorIssueSeverity.Warning);
        Assert.Contains(issues, i => i.Code == FloorIssueCode.RampNarrow);
    }

    [Fact]
    public void Import_Template_EntranceRamp_SlabAndFinishSlopeTogether()
    {
        AnalyzedDrawing drawing = new CenterLinePipeline().AnalyzeDrawing(OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dxf"));
        (InMemoryBuildingModel model, ImportModuleResult result) = Import(drawing, Array.Empty<RoomOutline>(),
            ImportCategories.Slabs.Key, ImportCategories.FloorFinishes.Key);

        FloorCreationRequest slab = model.Floors.Single(f => f.Request.IsStructural && f.Request.Slope is not null).Request;
        Assert.Equal((-450.0, new Vector2(18000, -11500), new Vector2(18000, -4500)), (slab.TopOffsetMm, slab.Slope!.Tail, slab.Slope.Head));
        Assert.Equal(450.0 / 7000.0, slab.Slope.Ratio, 9);

        FloorCreationRequest finish = model.Floors.Single(f => f.Request.Id.StartsWith("RP-", StringComparison.Ordinal)).Request;
        Assert.Equal(("CERAMIC-ANTISLIP", -380.0, "Ramp"), (finish.Type.FinishCode, finish.TopOffsetMm, finish.Comment));
        Assert.Equal(slab.Slope, finish.Slope);
        Assert.Equal(60, finish.Type.ThicknessOf(FloorTypeLayerRole.Screed), 6);
        Assert.Contains(result.Sections, s => s.Title == "Ramps" && s.Lines.Any(l => l.Contains("-0.45 → ±0.00, 6.4 %, 7 m long, 150 cm wide")));
    }

    [Fact]
    public void Import_SmallRampInARoom_TheScreedTakesUpTheRise_OneBelowTheScreedNeedsABody()
    {
        AnalyzedDrawing Drawing(string low, string high)
        {
            var doc = new DxfDocument();
            Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 6000, 4000);
            Rectangle(doc, Ramp, 2000, 1000, 1500, 1000);
            Line(doc, Ramp, 2000, 1500, 3500, 1500);
            Text(doc, "FLOOR-FINISH-CERAMIC-1", "Hall", 500, 500);
            Text(doc, "FLOOR-LEVEL", low, 2100, 1700);
            Text(doc, "FLOOR-LEVEL", high, 3400, 1700);
            Text(doc, "FLOOR-LEVEL", "±0.00", 500, 3000);
            Text(doc, "FLOOR-LEVEL", "±0.00", 600, 3000);
            return Analyze(doc);
        }

        RoomOutline[] hall = { new("101", new FloorBoundary(Loop(0, 0, 6000, 4000)), "1", "Hall") };
        (InMemoryBuildingModel model, ImportModuleResult result) = Import(Drawing("±0.00", "+0.03"), hall, ImportCategories.FloorFinishes.Key);

        FloorCreationRequest ramp = model.Floors.Single(f => f.Request.Id.StartsWith("RP-", StringComparison.Ordinal)).Request;
        Assert.Equal((100.0, true, (FloorSlopeArrow?)null), (ramp.TopOffsetMm, ramp.Type.IsSloped, ramp.Slope));   // at the high end
        Assert.Equal(new[] { -30.0, 0.0, 0.0, -30.0 }, ramp.Shape!.EdgeOffsets!.Select(e => Math.Round(e.OffsetMm, 6)));
        Assert.Single(model.Floors.Single(f => f.Request.Id == "RF-101").Request.Boundary.Holes);   // the hall is cut around it
        Assert.Contains(result.Sections, s => s.Title == "Ramps");

        // Down from the floor by 10 cm leaves no screed at the low end: it needs a slab under it.
        (_, ImportModuleResult tall) = Import(Drawing("-0.10", "±0.00"), hall, ImportCategories.FloorFinishes.Key);
        Assert.Contains(tall.Sections, s => s.Title == "Ramps not made" && s.Lines.Any(l => l.Contains(nameof(FloorIssueCode.RampNeedsBody))));
    }

    private static (InMemoryBuildingModel Model, ImportModuleResult Result) Import(AnalyzedDrawing drawing, RoomOutline[] rooms, params string[] categories)
    {
        var model = new InMemoryBuildingModel();
        var module = new FloorImportModule(
            new BuildingModelService(new InMemoryWallCreator(model), floorCreator: new InMemoryFloorCreator(model)),
            rooms: new InMemoryRoomHost(rooms));
        module.Plan(new ImportPlanContext(drawing, new ImportSessionOptions(baseLevelName: "Level 1"),
            new ExistingElementMatcher(ExistingElements.Empty), categories, skipExisting: true, new ImportBag()), new ImportBag());
        return (model, module.Create(new ImportBag()));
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

    private static void Line(DxfDocument doc, string layer, double x1, double y1, double x2, double y2)
    {
        if (!doc.Layers.Contains(layer))
            doc.Layers.Add(new Layer(layer));
        doc.Entities.Add(new Line(new netDxf.Vector2(x1, y1), new netDxf.Vector2(x2, y2)) { Layer = doc.Layers[layer] });
    }

    private static void Text(DxfDocument doc, string layer, string value, double x, double y)
    {
        if (!doc.Layers.Contains(layer))
            doc.Layers.Add(new Layer(layer));
        doc.Entities.Add(new Text(value, new netDxf.Vector2(x, y), 100) { Layer = doc.Layers[layer] });
    }

    private static AnalyzedDrawing Analyze(DxfDocument doc)
    {
        string path = Path.Combine(Path.GetTempPath(), $"Plan2BIM-ramp-{Guid.NewGuid():N}.dxf");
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
