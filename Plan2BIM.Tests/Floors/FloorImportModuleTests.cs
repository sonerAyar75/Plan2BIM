using Plan2BIM.Core.Pipeline;
using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.InMemory;
using netDxf.Entities;
using netDxf.Tables;
using netDxf;

namespace Plan2BIM.Tests.Floors;

/// <summary>The floor module with the in-memory creator, on a drawing with one slab and two finishes.</summary>
public sealed class FloorImportModuleTests
{
    private static readonly AnalyzedDrawing Drawing = CreateDrawing();

    private static readonly ImportSessionOptions Session = new(baseLevelName: "Level 1");

    private static AnalyzedDrawing CreateDrawing()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 5000);
        Rectangle(doc, "FLOOR-FINISH-CARPET-2", 0, 0, 5000, 5000);
        Rectangle(doc, "FLOOR-FINISH-CERAMIC-1", 5000, 0, 5000, 5000);
        Rectangle(doc, "FLOOR-FINISH-STONE-9", 2000, 6000, 1000, 1000);

        string path = Path.Combine(Path.GetTempPath(), $"Plan2BIM-floors-{Guid.NewGuid():N}.dxf");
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

    private static void Rectangle(DxfDocument doc, string layer, double x, double y, double w, double h)
    {
        if (!doc.Layers.Contains(layer))
            doc.Layers.Add(new Layer(layer));
        doc.Entities.Add(new Polyline2D(new netDxf.Vector2[]
        {
            new netDxf.Vector2(x, y), new netDxf.Vector2(x + w, y), new netDxf.Vector2(x + w, y + h), new netDxf.Vector2(x, y + h)
        }, true) { Layer = doc.Layers[layer] });
    }

    private static (FloorImportModule Module, InMemoryBuildingModel Model) Module()
    {
        var model = new InMemoryBuildingModel();
        var service = new BuildingModelService(new InMemoryWallCreator(model), floorCreator: new InMemoryFloorCreator(model));
        return (new FloorImportModule(service), model);
    }

    private static ImportPlanContext Context(IEnumerable<ImportCategory> categories, ExistingElements? existing = null)
    {
        var options = new ImportBag();
        options.Set(new FloorImportOptions { BuildUpDepthMm = 80 });
        return new ImportPlanContext(Drawing, Session, new ExistingElementMatcher(existing ?? ExistingElements.Empty),
            categories.Select(c => c.Key), skipExisting: true, options);
    }

    [Fact]
    public void Categories_SlabsAndFinishes_CountedInDrawing()
    {
        (FloorImportModule module, _) = Module();

        Assert.Equal(new[] { ImportCategories.Slabs, ImportCategories.FloorFinishes }, module.Categories);
        Assert.Equal(250, module.Order);
        Assert.Equal(1, module.CountInDrawing(ImportCategories.Slabs, Drawing));
        Assert.Equal(3, module.CountInDrawing(ImportCategories.FloorFinishes, Drawing));
        Assert.Equal(new[] { "CARPET", "CERAMIC", "STONE" }, FloorImportModule.FinishCodes(Drawing));
    }

    [Fact]
    public void PlanAndCreate_SlabAtLevel_FinishesWithScreed_IssuesReported()
    {
        (FloorImportModule module, InMemoryBuildingModel model) = Module();

        ImportModulePlan plan = module.Plan(Context(module.Categories), new ImportBag());
        ImportModuleResult result = module.Create(new ImportBag());

        // The stone finish (9 cm) is thicker than the 8 cm build-up and lies outside the slab.
        Assert.Equal(3, plan.ToCreate);
        Assert.Equal(3, result.Created);
        InMemoryFloorRecord slab = model.Floors.Single(f => f.Request.IsStructural);
        Assert.Equal(0, slab.Request.TopOffsetMm, 6);
        Assert.Equal("Level 1", slab.Request.LevelName);
        InMemoryFloorRecord carpet = model.Floors.Single(f => f.Request.Type.FinishCode == "CARPET");
        Assert.Equal(60, carpet.Request.Type.ThicknessOf(FloorTypeLayerRole.Screed), 6);
        Assert.Equal(80, carpet.Request.TopOffsetMm, 6);

        ImportReportSection errors = Assert.Single(result.Sections, s => s.Severity == ImportReportSeverity.Error);
        Assert.Contains(errors.Lines, l => l.Contains(nameof(FloorIssueCode.FinishThickerThanBuildUp)));
        Assert.False(result.IsComplete);
    }

    [Fact]
    public void Plan_OnlySlabs_CreatesNoFinishes()
    {
        (FloorImportModule module, InMemoryBuildingModel model) = Module();

        module.Plan(Context(new[] { ImportCategories.Slabs }), new ImportBag());
        module.Create(new ImportBag());

        Assert.True(Assert.Single(model.Floors).Request.IsStructural);
    }

    [Fact]
    public void Plan_NothingChosen_CreatesNothing()
    {
        (FloorImportModule module, InMemoryBuildingModel model) = Module();

        Assert.Equal(0, module.Plan(Context(Array.Empty<ImportCategory>()), new ImportBag()).ToCreate);
        ImportModuleResult result = module.Create(new ImportBag());

        Assert.False(result.Included);
        Assert.Empty(model.Floors);
    }

    [Fact]
    public void Plan_FloorsAlreadyInModel_AreSkipped()
    {
        (FloorImportModule first, InMemoryBuildingModel model) = Module();
        first.Plan(Context(first.Categories), new ImportBag());
        first.Create(new ImportBag());

        var existing = new ExistingElements(
            Array.Empty<ExistingWall>(), Array.Empty<ExistingColumn>(), Array.Empty<ExistingOpening>(),
            model.Floors.Select(f => new ExistingFloor(f.HostElementId, "Level 1", f.Request.IsStructural,
                f.Request.Boundary.Outer.Centroid, f.Request.Boundary.Outer.Area)).ToList());

        (FloorImportModule second, _) = Module();
        ImportModulePlan plan = second.Plan(Context(second.Categories, existing), new ImportBag());

        Assert.Equal(0, plan.ToCreate);
        Assert.Equal(1, plan.Skipped[ImportCategories.Slabs]);
        Assert.Equal(2, plan.Skipped[ImportCategories.FloorFinishes]);
    }

    [Fact]
    public void RoomLabels_GiveTheRoomsOfTheHostTheirFinishes()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 5000);
        Rectangle(doc, "FLOOR-FINISH-CERAMIC-1", 8000, 0, 2000, 5000);
        foreach (string name in new[] { "FLOOR-FINISH-CARPET-2", "FLOOR-FINISH-TILE-1", "ROOM-SEPARATION" })
            doc.Layers.Add(new Layer(name));
        doc.Entities.Add(new Text("Living room", new netDxf.Vector2(1000, 1000), 250) { Layer = doc.Layers["FLOOR-FINISH-CARPET-2"] });
        doc.Entities.Add(new Text("Kitchen", new netDxf.Vector2(6000, 1000), 250) { Layer = doc.Layers["FLOOR-FINISH-TILE-1"] });
        doc.Entities.Add(new Line(new netDxf.Vector2(5000, 0), new netDxf.Vector2(5000, 5000)) { Layer = doc.Layers["ROOM-SEPARATION"] });
        AnalyzedDrawing drawing = Analyze(doc);

        static FloorBoundary Square(double x, double w) => new(new FloorLoop(new[]
        {
            new Vector2(x, 0), new Vector2(x + w, 0), new Vector2(x + w, 5000), new Vector2(x, 5000)
        }));
        var rooms = new InMemoryRoomHost(new[]
        {
            new RoomOutline("101", Square(0, 5000)),
            new RoomOutline("102", Square(5000, 3000)),
            new RoomOutline("103", Square(8000, 2000))
        });
        var model = new InMemoryBuildingModel();
        var module = new FloorImportModule(
            new BuildingModelService(new InMemoryWallCreator(model), floorCreator: new InMemoryFloorCreator(model)),
            rooms: rooms);
        var options = new ImportBag();
        options.Set(new FloorImportOptions { BuildUpDepthMm = 80 });

        ImportModulePlan plan = module.Plan(new ImportPlanContext(drawing, Session, new ExistingElementMatcher(ExistingElements.Empty),
            new[] { ImportCategories.FloorFinishes.Key }, skipExisting: true, options), new ImportBag());
        ImportModuleResult result = module.Create(new ImportBag());

        Assert.Equal(3, plan.ToCreate); // the drawn bath and two labels
        Assert.Equal(3, model.Floors.Count);
        FloorCreationRequest living = model.Floors.Single(f => f.Request.Id == "RF-101").Request;
        Assert.Equal(("CARPET", 80.0), (living.Type.FinishCode, living.TopOffsetMm));
        Assert.Equal(25_000_000, living.Boundary.Area, 3);
        Assert.Equal(new RoomDescription("Kitchen", "TILE"), rooms.Descriptions["102"]);
        Assert.False(rooms.Descriptions.ContainsKey("103")); // keeps its drawn finish
        Assert.Equal("Level 1", rooms.LevelName);
        Assert.Single(rooms.Separations);
        ImportReportSection summary = Assert.Single(result.Sections, s => s.Title == "Room finishes");
        Assert.Equal(2, summary.Count);
        Assert.DoesNotContain(result.Sections, s => s.IsError);
    }

    [Fact]
    public void RoomLabels_WithoutRoomHost_ReportedAsNotUsed()
    {
        var doc = new DxfDocument();
        doc.Layers.Add(new Layer("FLOOR-FINISH-CARPET-2"));
        doc.Entities.Add(new Text("Hall", new netDxf.Vector2(1000, 1000), 250) { Layer = doc.Layers["FLOOR-FINISH-CARPET-2"] });
        AnalyzedDrawing drawing = Analyze(doc);
        (FloorImportModule module, InMemoryBuildingModel model) = Module();

        module.Plan(new ImportPlanContext(drawing, Session, new ExistingElementMatcher(ExistingElements.Empty),
            new[] { ImportCategories.FloorFinishes.Key }, skipExisting: false, new ImportBag()), new ImportBag());
        ImportModuleResult result = module.Create(new ImportBag());

        Assert.Empty(model.Floors);
        Assert.Equal(1, module.CountInDrawing(ImportCategories.FloorFinishes, drawing));
        Assert.Contains(result.Sections, s => s.Title == "Room finishes" && s.IsError);
    }

    private static AnalyzedDrawing Analyze(DxfDocument doc)
    {
        string path = Path.Combine(Path.GetTempPath(), $"Plan2BIM-rooms-{Guid.NewGuid():N}.dxf");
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
