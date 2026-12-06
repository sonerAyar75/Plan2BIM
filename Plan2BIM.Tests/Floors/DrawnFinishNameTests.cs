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
/// Drawn finishes (closed outlines on finish layers) need no room: they are made where they are
/// drawn, named by the label of the same finish standing in them, and commented with the room
/// around them when there is one.
/// </summary>
public sealed class DrawnFinishNameTests
{
    [Fact]
    public void Template_EntranceLanding_OutsideTheRooms_NamedByItsLabel()
    {
        AnalyzedDrawing drawing = new CenterLinePipeline().AnalyzeDrawing(OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dxf"));
        (InMemoryBuildingModel model, ImportModuleResult result) = Import(drawing, Array.Empty<RoomOutline>());

        FloorCreationRequest landing = model.Floors.Single(f => f.Request.Comment == "Entrance landing").Request;
        Assert.Equal(("CERAMIC-ANTISLIP", 70.0), (landing.Type.FinishCode, landing.TopOffsetMm));
        Assert.DoesNotContain(result.Sections, s => s.Lines.Any(l => l.Contains(nameof(FloorIssueCode.LabelInDrawnFinish))));
    }

    [Fact]
    public void DrawnFinishInARoom_CommentHasTheRoomAndItsLabel_ALabelOfAnotherFinishIsReported()
    {
        var doc = new DxfDocument();
        Rectangle(doc, "FLOOR-STRUCTURAL-15", 0, 0, 6000, 4000);
        Rectangle(doc, "FLOOR-FINISH-MARBLE-3", 1000, 1000, 2000, 1000);
        Text(doc, "FLOOR-FINISH-MARBLE-3", "Inlay", 1500, 1500);
        Text(doc, "FLOOR-FINISH-CARPET-2", "Rug", 2500, 1500);
        Text(doc, "FLOOR-FINISH-PARQUET-2", "Hall", 4500, 3000);
        AnalyzedDrawing drawing = Analyze(doc);

        (InMemoryBuildingModel model, ImportModuleResult result) = Import(drawing,
            new[] { new RoomOutline("101", new FloorBoundary(new FloorLoop(new[] { new Vector2(0, 0), new Vector2(6000, 0), new Vector2(6000, 4000), new Vector2(0, 4000) })), "1", "Hall") });

        FloorCreationRequest inlay = model.Floors.Single(f => f.Request.Type.FinishCode == "MARBLE").Request;
        Assert.Equal("1 Hall - Inlay", inlay.Comment);
        Assert.Contains(result.Sections, s => s.Lines.Any(l => l.Contains(nameof(FloorIssueCode.LabelInDrawnFinish)) && l.Contains("of another finish")));
    }

    private static (InMemoryBuildingModel Model, ImportModuleResult Result) Import(AnalyzedDrawing drawing, RoomOutline[] rooms)
    {
        var model = new InMemoryBuildingModel();
        var module = new FloorImportModule(
            new BuildingModelService(new InMemoryWallCreator(model), floorCreator: new InMemoryFloorCreator(model)),
            rooms: new InMemoryRoomHost(rooms));
        module.Plan(new ImportPlanContext(drawing, new ImportSessionOptions(baseLevelName: "Level 1"),
            new ExistingElementMatcher(ExistingElements.Empty), new[] { ImportCategories.FloorFinishes.Key },
            skipExisting: true, new ImportBag()), new ImportBag());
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

    private static void Text(DxfDocument doc, string layer, string value, double x, double y)
    {
        if (!doc.Layers.Contains(layer))
            doc.Layers.Add(new Layer(layer));
        doc.Entities.Add(new Text(value, new netDxf.Vector2(x, y), 100) { Layer = doc.Layers[layer] });
    }

    private static AnalyzedDrawing Analyze(DxfDocument doc)
    {
        string path = Path.Combine(Path.GetTempPath(), $"Plan2BIM-drawn-{Guid.NewGuid():N}.dxf");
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
