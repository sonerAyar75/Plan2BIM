using DxfToRevit.Core.Dxf;
using DxfToRevit.Core.Floors;
using DxfToRevit.Core.Import;
using DxfToRevit.Core.InMemory;
using netDxf.Entities;
using netDxf.Tables;
using netDxf;

namespace DxfToRevit.Tests.Floors;

/// <summary>The floor module with the in-memory creator, on a drawing with one slab and two finishes.</summary>
public sealed class FloorImportModuleTests
{
    private static readonly DxfDrawing Drawing = CreateDrawing();

    private static readonly ImportSessionOptions Session = new(baseLevelName: "Level 1");

    private static DxfDrawing CreateDrawing()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 10000, 5000);
        Rectangle(doc, "FLOOR-FINISH-CARPET-2", 0, 0, 5000, 5000);
        Rectangle(doc, "FLOOR-FINISH-CERAMIC-1", 5000, 0, 5000, 5000);
        Rectangle(doc, "FLOOR-FINISH-STONE-9", 2000, 6000, 1000, 1000);

        string path = Path.Combine(Path.GetTempPath(), $"DxfToRevit-floors-{Guid.NewGuid():N}.dxf");
        doc.Save(path);
        try
        {
            return new DxfCenterLinePipeline().AnalyzeDrawing(path);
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
        doc.Entities.Add(new Polyline2D(new[]
        {
            new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h)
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
        Assert.Equal(150, module.Order);
        Assert.Equal(1, module.CountInDrawing(ImportCategories.Slabs, Drawing));
        Assert.Equal(3, module.CountInDrawing(ImportCategories.FloorFinishes, Drawing));
        Assert.Equal(new[] { "CARPET", "CERAMIC", "STONE" }, FloorImportModule.FinishCodes(Drawing));
    }

    [Fact]
    public void PlanAndCreate_SlabBelowLevel_FinishesWithScreed_IssuesReported()
    {
        (FloorImportModule module, InMemoryBuildingModel model) = Module();

        ImportModulePlan plan = module.Plan(Context(module.Categories), new ImportBag());
        ImportModuleResult result = module.Create(new ImportBag());

        // The stone finish (9 cm) is thicker than the 8 cm build-up and lies outside the slab.
        Assert.Equal(3, plan.ToCreate);
        Assert.Equal(3, result.Created);
        InMemoryFloorRecord slab = model.Floors.Single(f => f.Request.IsStructural);
        Assert.Equal(-80, slab.Request.TopOffsetMm, 6);
        Assert.Equal("Level 1", slab.Request.LevelName);
        InMemoryFloorRecord carpet = model.Floors.Single(f => f.Request.Type.FinishCode == "CARPET");
        Assert.Equal(60, carpet.Request.Type.ThicknessOf(FloorTypeLayerRole.Screed), 6);
        Assert.Equal(0, carpet.Request.TopOffsetMm, 6);

        ImportReportSection errors = Assert.Single(result.Sections, s => s.IsError);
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
}
