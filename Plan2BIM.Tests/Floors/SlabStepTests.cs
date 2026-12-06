using Plan2BIM.Core.Pipeline;
using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.InMemory;
using netDxf;
using netDxf.Entities;
using netDxf.Tables;

namespace Plan2BIM.Tests.Floors;

/// <summary>Slab steps: holes of a slab with a slab level or level marks in them become lowered parts.</summary>
public sealed class SlabStepTests
{
    private const string SlabLayer = "FLOOR-STRUCTURAL-15";

    private static FloorLoop Loop(double x, double y, double w, double h) => new(new[]
    {
        new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h)
    });

    /// <summary>A 10 x 5 m slab with a hole at 6000..10000 x 200..4800, the bath.</summary>
    private static SlabModel SlabWithHole() =>
        new("S001", SlabLayer, "HS", new FloorBoundary(Loop(0, 0, 10200, 5000), new[] { Loop(6000, 200, 4000, 4600) }), 150)
        {
            HoleHandles = new[] { "HH" }
        };

    private static LevelMark Level(string layer, double x, double y, string text)
    {
        Assert.True(LevelMarkParser.TryParse(text, out double mm));
        return new LevelMark("L", layer, $"H{text}{x}", new Vector2(x, y), mm, text);
    }

    private static FloorFinishModel Finish(string id, FloorLoop loop) =>
        new(id, "FLOOR-FINISH-CERAMIC-1", "H" + id, new FloorBoundary(loop), "CERAMIC", 10);

    private static FloorInterpretation Interpret(FloorReadResult read) =>
        new FloorInterpreter(new FloorBuildUpCalculator(70)).Interpret(read);

    private static FloorReadResult Read(IReadOnlyList<FloorFinishModel> finishes, params LevelMark[] levels) =>
        new(new[] { SlabWithHole() }, finishes, Array.Empty<FloorIssue>())
        {
            SlabLevels = levels.Where(l => l.SourceLayer == SlabLayer).ToList(),
            LevelMarks = levels.Where(l => l.SourceLayer == "FLOOR-LEVEL").ToList()
        };

    [Fact]
    public void Read_SlabLevelTextsAndHoleHandles_OtherTextsOnTheSlabLayerIgnored()
    {
        var doc = new DxfDocument();
        var slab = new Layer(SlabLayer);
        doc.Entities.Add(new Polyline2D(new netDxf.Vector2[] { new netDxf.Vector2(0, 0), new netDxf.Vector2(5000, 0), new netDxf.Vector2(5000, 5000), new netDxf.Vector2(0, 5000) }, true) { Layer = slab });
        var hole = new Polyline2D(new netDxf.Vector2[] { new netDxf.Vector2(1000, 1000), new netDxf.Vector2(2000, 1000), new netDxf.Vector2(2000, 2000), new netDxf.Vector2(1000, 2000) }, true) { Layer = slab };
        doc.Entities.Add(hole);
        doc.Entities.Add(new Text("-0.25", new netDxf.Vector2(1500, 1500), 100) { Layer = slab });
        doc.Entities.Add(new Text("D1 slab", new netDxf.Vector2(3000, 3000), 100) { Layer = slab });

        FloorReadResult read = new FloorReader().Read(doc);

        SlabModel model = Assert.Single(read.Slabs);
        Assert.Equal(new[] { hole.Handle }, model.HoleHandles);
        LevelMark level = Assert.Single(read.SlabLevels);
        Assert.Equal((-250.0, "-0.25"), (level.ElevationMm, level.Text));
        Assert.Empty(read.LevelMarks);
        Assert.Empty(read.Labels);
        Assert.Empty(read.Issues);
    }

    [Fact]
    public void SlabLevel_DropsTheStep_TheFinishKeepsItsLevel_ScreedFillsTheRest()
    {
        FloorInterpretation result = Interpret(Read(
            new[] { Finish("F001", Loop(6000, 200, 4000, 4600)), Finish("F002", Loop(200, 200, 5600, 4600)) },
            Level(SlabLayer, 8000, 2500, "-0.25"),
            Level("FLOOR-LEVEL", 8000, 3000, "-0.02"),
            Level("FLOOR-LEVEL", 2000, 2000, "±0.00"), Level("FLOOR-LEVEL", 3000, 2000, "±0.00")));

        SlabStepPlan step = Assert.Single(result.SlabSteps);
        Assert.Equal(("S001-1", "HH", -250.0, "slab level -0.25"), (step.Step.Id, step.Step.Handle, step.Step.TopOffsetMm, step.Source));
        Assert.Equal(4000 * 4600, step.Step.Boundary.Area, 0);
        Assert.Equal(new[] { "S001", "S001-1" }, result.Slabs.Select(s => s.Id));

        Dictionary<string, FloorBuildUp> buildUps = result.Finishes.ToDictionary(f => f.Finish.Id, f => f.BuildUp);
        Assert.Equal((50.0, 290.0, -250.0), (buildUps["F001"].TopOffsetMm, buildUps["F001"].ScreedThicknessMm, buildUps["F001"].SlabOffsetMm));
        Assert.Equal((70.0, 60.0), (buildUps["F002"].TopOffsetMm, buildUps["F002"].ScreedThicknessMm));
        Assert.Contains(result.Issues, i => i.Code == FloorIssueCode.ScreedTooThick && i.Handle == "HF001");
        Assert.Contains(result.Issues, i => i.Code == FloorIssueCode.SlabStepDeeperThanSlab && i.Handle == "HH");
        Assert.DoesNotContain(result.Issues, i => i.Code is FloorIssueCode.FinishOutsideSlab or FloorIssueCode.LoweredBelowSlab);

        FloorCreationRequest request = new FloorCreationRequestFactory(new ImportSessionOptions(), new FloorImportOptions())
            .FromInterpretation(result).Single(r => r.Id == "S001-1");
        Assert.Equal((-250.0, true), (request.TopOffsetMm, request.IsStructural));
    }

    [Fact]
    public void LevelMarksOnly_TheStepDropsLikeTheFinish_ScreedAsUsual()
    {
        FloorInterpretation result = Interpret(Read(
            new[] { Finish("F001", Loop(6000, 200, 4000, 4600)) },
            Level("FLOOR-LEVEL", 8000, 3000, "-0.15"),
            Level("FLOOR-LEVEL", 2000, 2000, "±0.00"), Level("FLOOR-LEVEL", 3000, 2000, "±0.00")));

        SlabStepPlan step = Assert.Single(result.SlabSteps);
        Assert.Equal((-150.0, "level mark -0.15"), (step.Step.TopOffsetMm, step.Source));
        FloorBuildUp buildUp = Assert.Single(result.Finishes).BuildUp;
        Assert.Equal((-80.0, 60.0), (buildUp.TopOffsetMm, buildUp.ScreedThicknessMm));
        Assert.DoesNotContain(result.Issues, i => i.Severity == FloorIssueSeverity.Error);
        Assert.DoesNotContain(result.Issues, i => i.Code == FloorIssueCode.SlabStepDeeperThanSlab);
    }

    [Fact]
    public void HoleWithoutLevels_StaysAHole_MarkAtTheSlabLevel_IsAWarning()
    {
        FloorInterpretation plain = Interpret(Read(Array.Empty<FloorFinishModel>()));
        Assert.Empty(plain.SlabSteps);
        Assert.Single(Assert.Single(plain.Slabs).Boundary.Holes);

        FloorInterpretation atLevel = Interpret(Read(Array.Empty<FloorFinishModel>(),
            Level("FLOOR-LEVEL", 8000, 3000, "±0.00")));
        Assert.Empty(atLevel.SlabSteps);
        Assert.Contains(atLevel.Issues, i => i.Code == FloorIssueCode.SlabStepAtSlabLevel && i.Handle == "HH");
    }

    [Fact]
    public void ConflictingSlabLevels_AreAnError_SlabLevelOnTheSlab_IsNotUsed()
    {
        FloorInterpretation result = Interpret(Read(Array.Empty<FloorFinishModel>(),
            Level(SlabLayer, 7000, 2500, "-0.25"), Level(SlabLayer, 9000, 2500, "-0.30"),
            Level(SlabLayer, 2000, 2500, "-0.10")));

        Assert.Empty(result.SlabSteps);
        Assert.Contains(result.Issues, i => i.Code == FloorIssueCode.ConflictingSlabLevels && i.Severity == FloorIssueSeverity.Error);
        FloorIssue outside = Assert.Single(result.Issues, i => i.Code == FloorIssueCode.SlabLevelOutsideStep);
        Assert.Equal(new Vector2(2000, 2500), outside.LocationMm);
    }

    [Fact]
    public void FinishAcrossTheStepEdge_IsAWarning_AndStaysOnTheMainSlab()
    {
        FloorInterpretation result = Interpret(Read(
            new[] { Finish("F001", Loop(5000, 1000, 2000, 2000)) },
            Level(SlabLayer, 8000, 2500, "-0.10")));

        Assert.Contains(result.Issues, i => i.Code == FloorIssueCode.FinishAcrossSlabStep && i.Handle == "HF001");
        Assert.Equal(0, Assert.Single(result.Finishes).BuildUp.SlabOffsetMm);
    }

    [Fact]
    public void Import_RoomOnTheStep_ScreedFromTheStep_StepsInTheSummary()
    {
        var doc = new DxfDocument();
        Rectangle(doc, SlabLayer, 0, 0, 10200, 5000);
        Rectangle(doc, SlabLayer, 6000, 200, 4000, 4600);
        Text(doc, SlabLayer, "-0.25", 8000, 2500);
        Text(doc, "FLOOR-FINISH-TILE-1", "Bath", 8000, 1500);
        Text(doc, "FLOOR-FINISH-CARPET-2", "Living room", 2000, 1500);
        Text(doc, "FLOOR-LEVEL", "-0.02", 8000, 3500);
        Text(doc, "FLOOR-LEVEL", "±0.00", 2000, 3500);
        Text(doc, "FLOOR-LEVEL", "±0.00", 3000, 3500);
        AnalyzedDrawing drawing = Analyze(doc);

        var rooms = new InMemoryRoomHost(new[]
        {
            new RoomOutline("101", new FloorBoundary(Loop(200, 200, 5600, 4600))),
            new RoomOutline("102", new FloorBoundary(Loop(6000, 200, 4000, 4600)))
        });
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
        Assert.Equal(0, floors["S001"].TopOffsetMm, 6);
        Assert.Single(floors["S001"].Boundary.Holes);
        Assert.Equal(-250, floors["S001-1"].TopOffsetMm, 6);
        Assert.Equal(50, floors["RF-102"].TopOffsetMm, 6);
        Assert.Equal(290, floors["RF-102"].Type.ThicknessOf(FloorTypeLayerRole.Screed), 6);   // 7 cm build-up - 2 cm level + 25 cm drop - 1 cm tile
        Assert.Equal(70, floors["RF-101"].TopOffsetMm, 6);

        ImportReportSection steps = Assert.Single(result.Sections, s => s.Title == "Slab steps");
        Assert.Contains("25 cm lower (slab level -0.25)", Assert.Single(steps.Lines));
        Assert.Contains(result.Sections, s => s.Title == "Room floor warnings" && s.Lines.Any(l => l.Contains(nameof(FloorIssueCode.ScreedTooThick))));
        Assert.DoesNotContain(result.Sections, s => s.IsError);
    }

    [Fact]
    public void NestedSlabOfAnotherLayer_IsAStepWithItsOwnThickness_CutFromItsSlab()
    {
        var floor = new SlabModel("S001", SlabLayer, "HS", new FloorBoundary(Loop(0, 0, 10000, 5000)), 150);
        var platform = new SlabModel("S002", "FLOOR-STRUCTURAL-20", "HP", new FloorBoundary(Loop(6000, 1000, 3000, 3000)), 200);
        var thick = new SlabModel("S003", "FLOOR-STRUCTURAL-30", "HT", new FloorBoundary(Loop(1000, 1000, 1000, 1000)), 300);
        var read = new FloorReadResult(new[] { floor, platform, thick }, Array.Empty<FloorFinishModel>(), Array.Empty<FloorIssue>())
        {
            LevelMarks = new[] { Level("FLOOR-LEVEL", 7500, 2500, "+0.20"), Level("FLOOR-LEVEL", 4000, 4000, "±0.00"), Level("FLOOR-LEVEL", 4500, 4000, "±0.00") }
        };

        FloorInterpretation result = Interpret(read);

        Assert.DoesNotContain(result.Issues, i => i.Code == FloorIssueCode.Overlapping);
        Assert.Single(Assert.Single(result.Slabs, s => s.Id == "S001").Boundary.Holes);   // the thick part is cut; the platform stands on the slab
        Dictionary<string, SlabStepPlan> steps = result.SlabSteps.ToDictionary(s => s.Step.Id);
        Assert.Equal((200.0, 200.0, "level mark +0.20"), (steps["S002"].Step.TopOffsetMm, steps["S002"].Step.ThicknessMm, steps["S002"].Source));
        Assert.Equal((0.0, 300.0), (steps["S003"].Step.TopOffsetMm, steps["S003"].Step.ThicknessMm));   // a thicker part at the slab's level
        Assert.DoesNotContain(result.Issues, i => i.Code is FloorIssueCode.SlabStepDeeperThanSlab or FloorIssueCode.SlabStepAtSlabLevel);
        Assert.Equal(3, result.Slabs.Count);
    }

    [Fact]
    public void Import_PlatformInsideARoom_RoomCutAround_PlatformTakesItsOwnLabelAndLevel()
    {
        var doc = new DxfDocument();
        Rectangle(doc, SlabLayer, 0, 0, 10000, 5000);
        Rectangle(doc, "FLOOR-STRUCTURAL-20", 6000, 1000, 3000, 3000);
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
        Assert.Equal(200, floors["S002"].TopOffsetMm, 6);
        FloorCreationRequest hall = floors["RF-101"];
        Assert.Equal(("CERAMIC", 70.0, 1), (hall.Type.FinishCode, hall.TopOffsetMm, hall.Boundary.Holes.Count));
        FloorCreationRequest top = floors["RF-101-S002"];
        Assert.Equal(("MARBLE", 270.0, "1 Hall - Sculpture base"), (top.Type.FinishCode, top.TopOffsetMm, top.Comment));
        Assert.Equal(40, top.Type.ThicknessOf(FloorTypeLayerRole.Screed), 6);   // the usual 7 cm less the 3 cm marble
        Assert.Equal("CERAMIC / MARBLE", rooms.Descriptions["101"].FinishCode);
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
        string path = Path.Combine(Path.GetTempPath(), $"Plan2BIM-steps-{Guid.NewGuid():N}.dxf");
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
