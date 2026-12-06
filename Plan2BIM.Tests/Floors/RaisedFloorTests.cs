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
/// Raised floors: nested outlines, each the finished face of a material whose thickness (from its
/// layer) is measured back from it: a top, a side cladding and a body.
/// </summary>
public sealed class RaisedFloorTests
{
    private static FloorLoop Loop(double x, double y, double w, double h) => new(new[]
    {
        new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h)
    });

    /// <summary>A loop grown by a distance on every side.</summary>
    private static FloorLoop Grown(double x, double y, double w, double h, double by) => Loop(x - by, y - by, w + 2 * by, h + 2 * by);

    private static FloorFinishModel Finish(string id, string code, double cm, FloorLoop loop) =>
        new(id, $"FLOOR-FINISH-{code}-{cm}", "H" + id, new FloorBoundary(loop), code, cm * 10);

    private static RoomFinishLabel Label(string code, double cm, double x, double y, string text) =>
        new("R1", $"FLOOR-FINISH-{code}-{cm}", "HR1", new Vector2(x, y), code, cm * 10, text);

    private static LevelMark Mark(double x, double y, string text)
    {
        Assert.True(LevelMarkParser.TryParse(text, out double mm));
        return new LevelMark("L", "FLOOR-LEVEL", "HL" + x, new Vector2(x, y), mm, text);
    }

    private static readonly LevelMark[] Storey = { Mark(500, 500, "±0.00"), Mark(600, 500, "±0.00") };

    [Fact]
    public void ConcreteBodyWithSideCladdingAndOverhang()
    {
        // Platform 3000 x 2000 at (2000, 2000): concrete, marble 2 cm sides 2 cm outside it, marble 3 cm top 2 cm beyond the sides.
        var floor = new SlabModel("S001", "FLOOR-STRUCTURAL-15", "HS", new FloorBoundary(Loop(0, 0, 8000, 6000)), 150);
        var body = new SlabModel("S002", "FLOOR-STRUCTURAL-20", "HB", new FloorBoundary(Loop(2000, 2000, 3000, 2000)), 200);
        var read = new FloorReadResult(new[] { floor, body },
            new[] { Finish("F001", "MARBLE", 3, Grown(2000, 2000, 3000, 2000, 40)), Finish("F002", "MARBLE", 2, Grown(2000, 2000, 3000, 2000, 20)) },
            Array.Empty<FloorIssue>())
        {
            Labels = new[] { Label("MARBLE", 3, 2500, 2500, "Sculpture base") },
            LevelMarks = Storey.Append(Mark(3000, 3000, "+0.20")).ToList()
        };

        FloorInterpretation result = new FloorInterpreter(new FloorBuildUpCalculator(70)).Interpret(read);

        RaisedFloorPlan raised = Assert.Single(result.RaisedFloors);
        Assert.Equal(("F001", "F002", "S002", 200.0), (raised.Top.Id, raised.Side!.Id, raised.Step!.Step.Id, raised.LevelOffsetMm));
        Assert.Equal((20.0, 0.0), (Math.Round(raised.OverhangMm, 6), Math.Round(raised.MortarMm, 6)));
        Assert.Equal("Sculpture base", raised.Name);
        Assert.Null(raised.FillCode);
        Assert.Empty(result.DrawnFinishes);
        Assert.Empty(result.Finishes);
        Assert.Empty(result.RoomFinishes);   // the label is the top's
        Assert.DoesNotContain(result.Issues, i => i.Severity == FloorIssueSeverity.Error);
    }

    [Fact]
    public void CoincidingOutlines_TheLabelTellsTheTop_WithoutOneItIsUnclear()
    {
        FloorFinishModel[] outlines = { Finish("F001", "MARBLE", 3, Loop(2000, 2000, 3000, 2000)), Finish("F002", "MARBLE", 2, Loop(2000, 2000, 3000, 2000)) };
        FloorReadResult Read(params RoomFinishLabel[] labels) => new(Array.Empty<SlabModel>(), outlines, Array.Empty<FloorIssue>())
        {
            Labels = labels,
            LevelMarks = Storey.Append(Mark(3000, 3000, "+0.20")).ToList()
        };

        RaisedFloorPlan raised = Assert.Single(new FloorInterpreter(new FloorBuildUpCalculator(70))
            .Interpret(Read(Label("MARBLE", 3, 2500, 2500, "Base"))).RaisedFloors);
        Assert.Equal(("F001", "F002", 0.0), (raised.Top.Id, raised.Side!.Id, Math.Round(raised.OverhangMm, 6)));
        Assert.Equal("FILL", raised.FillCode);   // no body drawn: a fill, 2 cm in from the side cladding's face
        Assert.Equal(2960 * 1960, raised.BodyOutline.Area, 0);

        FloorInterpretation unclear = new FloorInterpreter(new FloorBuildUpCalculator(70)).Interpret(Read());
        Assert.Empty(unclear.RaisedFloors);
        Assert.Contains(unclear.Issues, i => i.Code == FloorIssueCode.RaisedTopUnclear);
    }

    [Fact]
    public void DrawnFill_IsTheBody_SideCladdingTooCloseIsAWarning()
    {
        var read = new FloorReadResult(Array.Empty<SlabModel>(),
            new[] { Finish("F001", "MARBLE", 3, Grown(2000, 2000, 3000, 2000, 40)), Finish("F002", "MARBLE", 2, Grown(2000, 2000, 3000, 2000, 10)) },
            Array.Empty<FloorIssue>())
        {
            Fills = new[] { new FloorFillOutline("HFL", "FLOOR-FILL-BRICK", "BRICK", Loop(2000, 2000, 3000, 2000)) },
            LevelMarks = Storey.Append(Mark(3000, 3000, "+0.20")).ToList()
        };

        FloorInterpretation result = new FloorInterpreter(new FloorBuildUpCalculator(70)).Interpret(read);

        RaisedFloorPlan raised = Assert.Single(result.RaisedFloors);
        Assert.Equal(("BRICK", true, "HFL"), (raised.FillCode, raised.FillDrawn, raised.FillHandle));
        Assert.Contains(result.Issues, i => i.Code == FloorIssueCode.SideCladdingIntoBody && i.Handle == "HF002");
    }

    [Fact]
    public void SingleOutline_StaysAnOrdinaryFinish_RaisedFloorWithoutLevelIsAWarning()
    {
        var single = new FloorReadResult(Array.Empty<SlabModel>(),
            new[] { Finish("F001", "MARBLE", 3, Loop(2000, 2000, 3000, 2000)) }, Array.Empty<FloorIssue>())
        {
            LevelMarks = Storey.Append(Mark(3000, 3000, "+0.20")).ToList()
        };
        FloorInterpretation plain = new FloorInterpreter(new FloorBuildUpCalculator(70)).Interpret(single);
        Assert.Empty(plain.RaisedFloors);
        Assert.Single(plain.Finishes);

        var flat = new FloorReadResult(Array.Empty<SlabModel>(),
            new[] { Finish("F001", "MARBLE", 3, Grown(2000, 2000, 3000, 2000, 40)), Finish("F002", "MARBLE", 2, Grown(2000, 2000, 3000, 2000, 20)) },
            Array.Empty<FloorIssue>())
        {
            LevelMarks = Storey
        };
        FloorInterpretation noLevel = new FloorInterpreter(new FloorBuildUpCalculator(70)).Interpret(flat);
        Assert.Empty(noLevel.RaisedFloors);
        Assert.Contains(noLevel.Issues, i => i.Code == FloorIssueCode.RaisedWithoutLevel);
        Assert.DoesNotContain(noLevel.Issues, i => i.Code == FloorIssueCode.Overlapping);
    }

    [Fact]
    public void Read_FillLayer_OutlinesAreFills_NotInvalidLayers()
    {
        var doc = new DxfDocument();
        doc.Entities.Add(new Polyline2D(new netDxf.Vector2[] { new netDxf.Vector2(0, 0), new netDxf.Vector2(1000, 0), new netDxf.Vector2(1000, 1000), new netDxf.Vector2(0, 1000) }, true)
            { Layer = new Layer("FLOOR-FILL-BRICK") });
        doc.Entities.Add(new Circle(new netDxf.Vector2(3000, 0), 500) { Layer = new Layer("FLOOR-FILL") });

        FloorReadResult read = new FloorReader().Read(doc);

        Assert.Equal(new[] { "BRICK", "FILL" }, read.Fills.Select(f => f.Code));
        Assert.Empty(read.Issues);
        Assert.Empty(read.Slabs);
        Assert.Empty(read.Finishes);
    }

    [Fact]
    public void Import_RaisedFloorInARoom_TopWithCladding_FillBody_RoomFinishRunsUnderTheCladding()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 5000);
        Rectangle(doc, "FLOOR-FINISH-MARBLE-3", 5960, 960, 3080, 3080);   // top, 2 cm beyond the sides
        Rectangle(doc, "FLOOR-FINISH-MARBLE-2", 5980, 980, 3040, 3040);   // side cladding's face
        Text(doc, "FLOOR-FINISH-CERAMIC-1", "Hall", 2000, 1500);
        Text(doc, "FLOOR-FINISH-MARBLE-3", "Sculpture base", 7500, 2000);
        Text(doc, "FLOOR-LEVEL", "+0.20", 7500, 3000);
        Text(doc, "FLOOR-LEVEL", "±0.00", 2000, 3500);
        Text(doc, "FLOOR-LEVEL", "±0.00", 3000, 3500);
        AnalyzedDrawing drawing = Analyze(doc);

        var rooms = new InMemoryRoomHost(new[] { new RoomOutline("101", new FloorBoundary(Loop(200, 200, 9600, 4600)), "1", "Hall") });
        var model = new InMemoryBuildingModel();
        var module = new FloorImportModule(
            new BuildingModelService(new InMemoryWallCreator(model), floorCreator: new InMemoryFloorCreator(model)),
            rooms: rooms);

        module.Plan(new ImportPlanContext(drawing, new ImportSessionOptions(baseLevelName: "Level 1"),
            new ExistingElementMatcher(ExistingElements.Empty),
            new[] { ImportCategories.Slabs.Key, ImportCategories.FloorFinishes.Key },
            skipExisting: true, new ImportBag()), new ImportBag());
        ImportModuleResult result = module.Create(new ImportBag());

        Dictionary<string, FloorCreationRequest> floors = model.Floors.ToDictionary(f => f.Request.Id, f => f.Request);
        FloorCreationRequest hall = floors["RF-101"];
        Assert.Equal(("CERAMIC", 70.0), (hall.Type.FinishCode, hall.TopOffsetMm));
        Assert.Equal(3000 * 3000, hall.Boundary.Holes.Single().Area, 0);   // cut at the body: the floor runs under the side cladding

        FloorCreationRequest top = floors.Values.Single(f => f.Type.FinishCode == "MARBLE");
        Assert.Equal((270.0, 3080.0 * 3080.0, "1 Hall - Sculpture base"), (top.TopOffsetMm, Math.Round(top.Boundary.Area), top.Comment));
        Assert.Equal(new FloorEdgeCladding("MARBLE", null, 20, 30, 170, 20, "FLOOR-FINISH-MARBLE-2"),
            top.EdgeCladding! with { InsetMm = Math.Round(top.EdgeCladding!.InsetMm, 6) });

        FloorCreationRequest fill = floors[$"FL-{top.Id}"];
        Assert.Equal(("FILL", 200.0, 200.0, false), (fill.Type.FillCode, fill.TopOffsetMm, fill.Type.TotalThicknessMm, fill.IsStructural));
        Assert.Equal(3000 * 3000, fill.Boundary.Area, 0);   // 2 cm in from the side cladding's face

        Assert.Equal("CERAMIC / MARBLE", rooms.Descriptions["101"].FinishCode);
        ImportReportSection section = Assert.Single(result.Sections, s => s.Title == "Raised floors");
        Assert.Contains(section.Lines, l => l.Contains("Sculpture base: top MARBLE 3 cm at +0.20, sides MARBLE 2 cm, 17 cm high, overhang 2 cm"));
        Assert.DoesNotContain(result.Sections, s => s.IsError || s.Severity == ImportReportSeverity.Warning);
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
        string path = Path.Combine(Path.GetTempPath(), $"Plan2BIM-raised-{Guid.NewGuid():N}.dxf");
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
