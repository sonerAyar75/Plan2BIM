using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.InMemory;
using Plan2BIM.Core.Geometry;
using static Plan2BIM.Tests.Openings.OpeningTestFixtures;

namespace Plan2BIM.Tests.Floors;

/// <summary>Thresholds under the doors and passages of <c>Samples/SampleRooms.dxf</c>.</summary>
public sealed class ThresholdTests
{
    private static readonly AnalyzedDrawing Drawing = new CenterLinePipeline().AnalyzeDrawing(TestDataPath("SampleRooms.dxf"));

    private static FloorBoundary Rect(double x1, double y1, double x2, double y2) => new(new FloorLoop(new[]
    {
        new Vector2(x1, y1), new Vector2(x2, y1), new Vector2(x2, y2), new Vector2(x1, y2)
    }));

    /// <summary>The rooms Revit would find: living room, kitchen and bedroom (the bath is drawn).</summary>
    private static InMemoryRoomHost Rooms() => new(new[]
    {
        new RoomOutline("101", Rect(200, 4000, 6000, 7800)),
        new RoomOutline("102", Rect(200, 200, 6000, 4000)),
        new RoomOutline("103", Rect(6100, 4100, 11800, 7800)),
        new RoomOutline("104", Rect(6100, 200, 11800, 4000))
    });

    private static (ImportModuleResult Result, InMemoryBuildingModel Model) Import(FloorImportOptions options)
    {
        var model = new InMemoryBuildingModel();
        var module = new FloorImportModule(
            new BuildingModelService(new InMemoryWallCreator(model), floorCreator: new InMemoryFloorCreator(model)),
            rooms: Rooms());
        var bag = new ImportBag();
        bag.Set(options);
        module.Plan(new ImportPlanContext(Drawing, new ImportSessionOptions(baseLevelName: "Level 1"),
            new ExistingElementMatcher(ExistingElements.Empty),
            new[] { ImportCategories.FloorFinishes.Key, ImportCategories.Doors.Key, ImportCategories.EmptyOpenings.Key },
            skipExisting: true, bag), new ImportBag());
        return (module.Create(new ImportBag()), model);
    }

    [Fact]
    public void Doorways_DoorsAndPassagesOnly_RectangleAcrossTheWall_SwingSideFirst()
    {
        IReadOnlyList<ThresholdModel> doorways = new ThresholdPlanner().Doorways(Drawing.Analysis.Openings, doors: true, passages: true);

        // Three doors; the vent (an empty opening with a sill) and the windows have no threshold.
        Assert.Equal(new[] { "D001", "D002", "D003" }, doorways.Select(d => d.OpeningId));
        ThresholdModel entrance = doorways[0];
        Assert.Equal(1000 * 200, entrance.Boundary.Area, 3);
        Assert.True(entrance.SwingPointMm.X > 200);   // opens into the flat
        Assert.True(entrance.OtherPointMm.X < 0);
        Assert.Empty(new ThresholdPlanner().Doorways(Drawing.Analysis.Openings, doors: false, passages: true));
    }

    [Fact]
    public void Import_ThresholdsTakeTheFinishOfTheSwingRoom()
    {
        (ImportModuleResult result, InMemoryBuildingModel model) = Import(new FloorImportOptions());

        Dictionary<string, FloorCreationRequest> thresholds = model.Floors
            .Select(f => f.Request).Where(r => r.Id.StartsWith("TH-", StringComparison.Ordinal))
            .ToDictionary(r => r.Id);
        Assert.Equal("CERAMIC", thresholds["TH-D001"].Type.FinishCode);          // entrance → kitchen
        Assert.Equal("CARPET", thresholds["TH-D002"].Type.FinishCode);           // living room → bedroom
        Assert.Equal("CERAMIC-ANTISLIP", thresholds["TH-D003"].Type.FinishCode); // kitchen → drawn bath
        Assert.All(thresholds.Values, r => Assert.True(r.Type.IsThreshold));
        // The bath is marked -0.02: the threshold of its door lies at the bath's level.
        Assert.Equal(new[] { 70.0, 70.0, 50.0 }, new[] { "TH-D001", "TH-D002", "TH-D003" }.Select(id => thresholds[id].TopOffsetMm));
        ImportReportSection section = Assert.Single(result.Sections, s => s.Title == "Thresholds");
        Assert.Equal(3, section.Count);
    }

    [Fact]
    public void Import_FixedThresholdFinish_OrNoThresholds()
    {
        (_, InMemoryBuildingModel marble) = Import(new FloorImportOptions { ThresholdCode = "marble", ThresholdThicknessMm = 20 });
        (ImportModuleResult none, InMemoryBuildingModel model) = Import(new FloorImportOptions { CreateThresholds = false });

        Assert.Equal(new[] { ("MARBLE", 50.0), ("MARBLE", 50.0), ("MARBLE", 30.0) },
            marble.Floors.Where(f => f.Request.Id.StartsWith("TH-", StringComparison.Ordinal))
                .OrderBy(f => f.Request.Id, StringComparer.Ordinal)
                .Select(f => (f.Request.Type.FinishCode!, f.Request.Type.ThicknessOf(FloorTypeLayerRole.Screed))));
        Assert.DoesNotContain(model.Floors, f => f.Request.Id.StartsWith("TH-", StringComparison.Ordinal));
        Assert.DoesNotContain(none.Sections, s => s.Title == "Thresholds");
    }

    [Fact]
    public void Settings_RoomsAndThresholds_ToOptions_RoomLabelsCanBeSwitchedOff()
    {
        FloorImportOptions options = new FloorImportSettings
        {
            UseRoomLabels = false, CreateThresholds = true, ThresholdCode = " marble ", ThresholdThicknessCm = 3
        }.ToOptions();

        Assert.False(options.UseRoomLabels);
        Assert.Equal(("MARBLE", 30.0), (options.ThresholdCode, options.ThresholdThicknessMm));
        Assert.Null(new FloorImportSettings { ThresholdCode = " " }.ToOptions().ThresholdCode);

        (ImportModuleResult result, InMemoryBuildingModel model) = Import(options);

        Assert.DoesNotContain(model.Floors, f => f.Request.Id.StartsWith("RF-", StringComparison.Ordinal));
        Assert.Contains(result.Sections, s => s.Title == "Room finishes" && s.Lines[0].Contains("switched off"));
        // Only the bath is drawn: the door into it still gets the fixed marble threshold, so do the others.
        Assert.Equal(3, model.Floors.Count(f => f.Request.Id.StartsWith("TH-", StringComparison.Ordinal)));
    }

    [Fact]
    public void FinishOf_FixedThenSwingThenOtherSide()
    {
        var doorway = new ThresholdModel("D1", "H", Rect(0, 0, 900, 100), new Vector2(450, 300), new Vector2(450, -200));
        (string, double)? Finish(Vector2 p) => p.Y > 0 ? null : ("TILE", 10);

        Assert.Equal(("TILE", 10.0), ThresholdPlanner.FinishOf(doorway, Finish));
        Assert.Equal(("MARBLE", 20.0), ThresholdPlanner.FinishOf(doorway, Finish, ("MARBLE", 20)));
        Assert.Null(ThresholdPlanner.FinishOf(doorway, _ => null));
    }
}
