using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Pipeline;
using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.InMemory;
using netDxf;
using netDxf.Blocks;
using netDxf.Entities;
using static Plan2BIM.Tests.Openings.OpeningTestFixtures;

namespace Plan2BIM.Tests.Floors;

/// <summary>Level marks on <c>FLOOR-LEVEL</c>: reading, the storey datum and raised or lowered areas.</summary>
public sealed class LevelMarkTests
{
    private static FloorBoundary Square(double x, double y, double w, double h) => new(new FloorLoop(new[]
    {
        new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h)
    }));

    private static LevelMark Mark(double x, double y, string text)
    {
        Assert.True(LevelMarkParser.TryParse(text, out double mm));
        return new LevelMark("L", "FLOOR-LEVEL", "H" + text + x, new Vector2(x, y), mm, text);
    }

    private static FloorFinishModel Finish(string id, double x) =>
        new(id, "FLOOR-FINISH-CERAMIC-1", "H" + id, Square(x, 0, 1000, 1000), "CERAMIC", 10);

    [Theory]
    [InlineData("±0.00", 0)]
    [InlineData("+-0.00", 0)]
    [InlineData("%%p0.00", 0)]
    [InlineData("+0.30", 300)]
    [InlineData("-0.30", -300)]
    [InlineData(" + 3.50 ", 3500)]
    [InlineData("0,50", 500)]
    public void Parse_LevelsInMetres(string text, double mm)
    {
        Assert.True(LevelMarkParser.TryParse(text, out double result));
        Assert.Equal(mm, result, 6);
    }

    [Theory]
    [InlineData("")]
    [InlineData("+")]
    [InlineData("KOT")]
    [InlineData("0.30m")]
    [InlineData("±0.02")]     // plus-minus only before zero: up or down?
    [InlineData("+-0.30")]
    [InlineData("%%p0.10")]
    public void Parse_NotALevel(string text) => Assert.False(LevelMarkParser.TryParse(text, out _));

    [Fact]
    public void Datum_MostFrequent_ThenNearestToZero()
    {
        Assert.Equal(0, LevelMarkPlanner.Datum(new[] { Mark(0, 0, "±0.00"), Mark(0, 0, "±0.00"), Mark(0, 0, "-0.30") }));
        Assert.Equal(3500, LevelMarkPlanner.Datum(new[] { Mark(0, 0, "+3.80"), Mark(0, 0, "+3.50") }));
        Assert.Null(LevelMarkPlanner.Datum(Array.Empty<LevelMark>()));
        Assert.Equal("+0.30", LevelMarkParser.Format(300));
        Assert.Equal("±0.00", LevelMarkParser.Format(0));
        Assert.Equal("-0.02", LevelMarkParser.Format(-20));
    }

    [Fact]
    public void Read_BlocksWithALevelAttributeAndTexts_OnTheLevelLayerOnly()
    {
        var doc = new DxfDocument();
        var layer = new netDxf.Tables.Layer("FLOOR-LEVEL");
        var block = new Block("level");
        block.AttributeDefinitions.Add(new AttributeDefinition("NOTE"));
        block.AttributeDefinitions.Add(new AttributeDefinition("LEVEL"));
        var blank = new Block("blank");
        blank.AttributeDefinitions.Add(new AttributeDefinition("NOTE"));

        var mark = new Insert(block, new netDxf.Vector2(100, 200)) { Layer = layer };
        mark.Attributes.AttributeWithTag("NOTE").Value = "step";
        mark.Attributes.AttributeWithTag("LEVEL").Value = "+0.30";
        doc.Entities.Add(mark);
        doc.Entities.Add(new Insert(blank, new netDxf.Vector2(0, 0)) { Layer = layer });
        doc.Entities.Add(new Text("-0.02", new netDxf.Vector2(500, 0), 100) { Layer = layer });
        doc.Entities.Add(new Text("+1.00", new netDxf.Vector2(900, 0), 100) { Layer = new netDxf.Tables.Layer("NOTES") });
        doc.Entities.Add(new Polyline2D(new netDxf.Vector2[] { new netDxf.Vector2(0, 0), new netDxf.Vector2(10, 0), new netDxf.Vector2(0, 10) }, true) { Layer = layer });

        FloorReadResult read = new FloorReader().Read(doc);

        Assert.Equal(new[] { (300.0, "+0.30"), (-20.0, "-0.02") }, read.LevelMarks.Select(m => (m.ElevationMm, m.Text)));
        Assert.Equal(new Vector2(100, 200), read.LevelMarks[0].PositionMm);
        FloorIssue issue = Assert.Single(read.Issues);
        Assert.Equal(FloorIssueCode.InvalidLevelMark, issue.Code);
    }

    [Fact]
    public void Interpret_DrawnFinishes_RaisedLoweredConflicting()
    {
        var read = new FloorReadResult(
            Array.Empty<SlabModel>(),
            new[] { Finish("F001", 0), Finish("F002", 2000), Finish("F003", 4000), Finish("F004", 6000), Finish("F005", 8000) },
            Array.Empty<FloorIssue>())
        {
            LevelMarks = new[]
            {
                Mark(500, 500, "±0.00"), Mark(600, 500, "±0.00"),
                Mark(2500, 500, "+0.30"),
                Mark(4500, 500, "-0.02"),
                Mark(6500, 500, "-0.10"),
                Mark(8400, 500, "+0.10"), Mark(8600, 500, "+0.20")
            }
        };

        FloorInterpretation result = new FloorInterpreter(new FloorBuildUpCalculator(70)).Interpret(read);
        Dictionary<string, FloorBuildUp> buildUps = result.Finishes.ToDictionary(f => f.Finish.Id, f => f.BuildUp);

        Assert.Equal(0, result.LevelDatumMm);
        Assert.Equal((70.0, 60.0), (buildUps["F001"].TopOffsetMm, buildUps["F001"].ScreedThicknessMm));
        Assert.Equal((370.0, 360.0), (buildUps["F002"].TopOffsetMm, buildUps["F002"].ScreedThicknessMm));
        Assert.Equal((50.0, 40.0), (buildUps["F003"].TopOffsetMm, buildUps["F003"].ScreedThicknessMm));
        Assert.DoesNotContain("F004", buildUps.Keys);   // 10 cm lower leaves no room above the slab
        Assert.Contains(result.Issues, i => i.Code == FloorIssueCode.LoweredBelowSlab && i.Handle == "HF004");
        Assert.Equal(70, buildUps["F005"].TopOffsetMm, 6);
        Assert.Contains(result.Issues, i => i.Code == FloorIssueCode.ConflictingLevelMarks && i.Handle == "HF005");

        FloorCreationRequest raised = new FloorCreationRequestFactory(new ImportSessionOptions(), new FloorImportOptions())
            .FromInterpretation(result).Single(r => r.Id == "F002");
        Assert.Equal(370, raised.TopOffsetMm, 6);
    }

    [Fact]
    public void SampleRooms_BathTwoCentimetresLower()
    {
        AnalyzedDrawing drawing = new CenterLinePipeline().AnalyzeDrawing(TestDataPath("SampleRooms.dxf"));
        FloorInterpretation floors = new FloorInterpreter(new FloorBuildUpCalculator(70))
            .Interpret(new FloorReader().Read(drawing.Plan));

        Assert.Equal(4, floors.LevelMarks.Count);
        Assert.Equal(0, floors.LevelDatumMm);
        FloorBuildUp bath = Assert.Single(floors.Finishes).BuildUp;
        Assert.Equal((-20.0, 50.0, 40.0), (bath.LevelOffsetMm, bath.TopOffsetMm, bath.ScreedThicknessMm));
    }

    [Fact]
    public void Import_RoomsRaisedByTheirMarks_ThresholdsFollow_UnusedMarksReported()
    {
        AnalyzedDrawing drawing = new CenterLinePipeline().AnalyzeDrawing(TestDataPath("SampleRooms.dxf"));
        // The kitchen two steps up, the bedroom marked twice with different levels, and a mark outside the flat.
        PlanDrawing plan = drawing.Plan;
        DrawingBlockReference kitchen = plan.OfType<DrawingBlockReference>().Single(i => i.Layer == "FLOOR-LEVEL" && i.Position.Y == 1600);
        DrawingBlockReference raised = kitchen with
        {
            Attributes = kitchen.Attributes.Select(a => a.Tag == "LEVEL" ? a with { Value = "+0.30" } : a).ToList()
        };
        plan = plan.WithEntities(plan.Entities
            .Select(e => ReferenceEquals(e, kitchen) ? raised : e)
            .Append(new DrawingText("T1", "FLOOR-LEVEL", PlanFacing.Up, new Vector2(9000, 6600), "+0.30"))
            .Append(new DrawingText("T2", "FLOOR-LEVEL", PlanFacing.Up, new Vector2(20000, 0), "+0.50")));
        drawing = new AnalyzedDrawing(drawing.Path, plan, drawing.Analysis);

        var model = new InMemoryBuildingModel();
        var module = new FloorImportModule(
            new BuildingModelService(new InMemoryWallCreator(model), floorCreator: new InMemoryFloorCreator(model)),
            rooms: new InMemoryRoomHost(new[]
            {
                new RoomOutline("101", Square(200, 4000, 5800, 3800)),
                new RoomOutline("102", Square(200, 200, 5800, 3800)),
                new RoomOutline("103", Square(6100, 4100, 5700, 3700)),
                new RoomOutline("104", Square(6100, 200, 5700, 3800))
            }));
        module.Plan(new ImportPlanContext(drawing, new ImportSessionOptions(baseLevelName: "Level 1"),
            new ExistingElementMatcher(ExistingElements.Empty),
            new[] { ImportCategories.FloorFinishes.Key, ImportCategories.Doors.Key },
            skipExisting: true, new ImportBag()), new ImportBag());
        ImportModuleResult result = module.Create(new ImportBag());

        Dictionary<string, double> top = model.Floors.ToDictionary(f => f.Request.Id, f => f.Request.TopOffsetMm);
        Assert.Equal(370, top["RF-102"], 6);   // kitchen, screed 70 + 300 - 10
        Assert.Equal(70, top["RF-103"], 6);    // bedroom: conflicting marks, stays on the storey level
        Assert.Equal(370, top["TH-D001"], 6);  // the entrance opens into the kitchen
        Assert.Equal(50, top["TH-D003"], 6);   // the bath door
        Assert.Contains(result.Sections, s => s.Title == "Room floor warnings" && s.Severity == ImportReportSeverity.Warning && s.Lines.Any(l => l.Contains("ConflictingLevelMarks")));
        ImportReportSection levels = Assert.Single(result.Sections, s => s.Title == "Level marks");
        Assert.Contains(levels.Lines, l => l.Contains("+0.30") && l.Contains("30 cm higher"));
        Assert.Contains(result.Sections, s => s.Title == "Level mark warnings" && s.Severity == ImportReportSeverity.Warning && s.Lines.Any(l => l.Contains("+0.50")));
    }
}
