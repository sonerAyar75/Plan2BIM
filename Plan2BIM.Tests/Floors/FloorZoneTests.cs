using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.InMemory;
using Plan2BIM.Core.Geometry;
using static Plan2BIM.Tests.Openings.OpeningTestFixtures;

namespace Plan2BIM.Tests.Floors;

/// <summary>
/// Zones on <c>FLOOR-ZONE</c>: parts of a room with a finish of their own (a border, the middle),
/// given by the labels standing in them; the room's finish is laid around them.
/// </summary>
public sealed class FloorZoneTests
{
    private static FloorLoop Square(double x, double y, double w, double h) => new(new[]
    {
        new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h)
    });

    private static FloorZoneOutline Zone(string handle, double x, double y, double w, double h) =>
        new(handle, "FLOOR-ZONE", Square(x, y, w, h));

    private static RoomFinishLabel Label(string id, string code, double cm, double x, double y, string text = "") =>
        new(id, $"FLOOR-FINISH-{code}-{cm}", "H" + id, new Vector2(x, y), code, cm * 10, text);

    [Fact]
    public void Plan_BorderAndMiddle_RingCutAroundTheMiddle_OtherLabelsForTheRoom()
    {
        var issues = new List<FloorIssue>();
        (IReadOnlyList<FloorFinishModel> zones, IReadOnlyList<RoomFinishLabel> roomLabels) = FloorZonePlanner.Plan(
            new[] { Zone("A", 0, 0, 1000, 1000), Zone("B", 100, 100, 800, 800) },
            new[]
            {
                Label("R1", "LAMINATE", 1, -500, 0, "Bedroom"),
                Label("R2", "MARBLE", 3, 50, 50, "Border"),
                Label("R3", "CARPET", 2, 500, 500)
            },
            issues);

        Assert.Empty(issues);
        Assert.Equal("R1", Assert.Single(roomLabels).Id);
        FloorFinishModel border = zones.Single(z => z.Code == "MARBLE");
        FloorFinishModel middle = zones.Single(z => z.Code == "CARPET");
        Assert.Equal(("A", "Border", 1), (border.Handle, border.ZoneName, border.Boundary.Holes.Count));
        Assert.Equal(1_000_000 - 640_000, border.Boundary.Area, 3);
        Assert.Equal((640_000.0, 0), (middle.Boundary.Area, middle.Boundary.Holes.Count));
        Assert.Equal(30, border.FinishThicknessMm);
        Assert.All(zones, z => Assert.StartsWith("Z", z.Id));
    }

    [Fact]
    public void Plan_UnlabelledZoneInBetween_KeepsTheFinishAround()
    {
        var issues = new List<FloorIssue>();
        (IReadOnlyList<FloorFinishModel> zones, _) = FloorZonePlanner.Plan(
            new[] { Zone("A", 0, 0, 1000, 1000), Zone("B", 100, 100, 800, 800), Zone("C", 200, 200, 600, 600) },
            new[] { Label("R1", "MARBLE", 3, 50, 50), Label("R2", "CARPET", 2, 500, 500) },
            issues);

        FloorIssue warning = Assert.Single(issues);
        Assert.Equal((FloorIssueCode.ZoneWithoutLabel, "B"), (warning.Code, warning.Handle));
        FloorFinishModel outer = zones.Single(z => z.Handle == "A");
        Assert.Equal(360_000, Assert.Single(outer.Boundary.Holes).Area, 3);   // cut around C, not B
    }

    [Fact]
    public void Plan_CrossingOutlinesAndConflictingLabels_AreErrors()
    {
        var issues = new List<FloorIssue>();
        (IReadOnlyList<FloorFinishModel> zones, IReadOnlyList<RoomFinishLabel> roomLabels) = FloorZonePlanner.Plan(
            new[] { Zone("A", 0, 0, 1000, 1000), Zone("B", 500, 500, 1000, 1000), Zone("C", 3000, 0, 500, 500) },
            new[]
            {
                Label("R1", "MARBLE", 3, 100, 100),
                Label("R2", "CARPET", 2, 3100, 100), Label("R3", "PARQUET", 2, 3200, 100)
            },
            issues);

        Assert.Empty(zones);
        Assert.Empty(roomLabels);   // a label in crossing zones is not the room's
        Assert.Equal(2, issues.Count(i => i.Code == FloorIssueCode.ZoneOutlinesCross));
        Assert.Contains(issues, i => i.Code == FloorIssueCode.ConflictingZoneLabels && i.Handle == "C");
    }

    [Fact]
    public void Interpret_Template_BorderAndMiddleOfBedroom1()
    {
        AnalyzedDrawing drawing = new CenterLinePipeline().AnalyzeDrawing(TestDataPath("Plan2BIM-Template.dxf"));
        FloorInterpretation floors = new FloorInterpreter(new FloorBuildUpCalculator(70))
            .Interpret(new FloorReader().Read(drawing.Plan));

        Assert.DoesNotContain(floors.Issues, i => i.Code == FloorIssueCode.InvalidLayerName);
        List<FloorFinishPlan> zones = floors.Finishes.Where(f => f.Finish.IsZone).ToList();
        Assert.Equal(new[] { ("CARPET", 6.418), ("MARBLE", 3.645) },
            zones.Select(z => (z.Finish.Code, Math.Round(z.Finish.Boundary.Area / 1e6, 3))).OrderBy(z => z.Code));
        Assert.All(zones, z => Assert.Equal(70, z.BuildUp.TopOffsetMm, 6));   // same finished floor
        Assert.Equal(40, zones.Single(z => z.Finish.Code == "MARBLE").BuildUp.ScreedThicknessMm, 6);
        Assert.DoesNotContain(floors.RoomFinishes, r => r.Label.RoomName == "xx");
    }

    [Fact]
    public void Import_Template_RoomCutAroundItsZones_CommentsAndFinishList()
    {
        AnalyzedDrawing drawing = new CenterLinePipeline().AnalyzeDrawing(TestDataPath("Plan2BIM-Template.dxf"));
        var model = new InMemoryBuildingModel();
        var rooms = new InMemoryRoomHost(new[] { new RoomOutline("7", new FloorBoundary(Square(1000, 6000, 8500, 5400)), "201") });
        var module = new FloorImportModule(
            new BuildingModelService(new InMemoryWallCreator(model), floorCreator: new InMemoryFloorCreator(model)),
            rooms: rooms);

        module.Plan(new ImportPlanContext(drawing, new ImportSessionOptions(baseLevelName: "Level 1"),
            new ExistingElementMatcher(ExistingElements.Empty), new[] { ImportCategories.FloorFinishes.Key },
            skipExisting: true, new ImportBag()), new ImportBag());
        ImportModuleResult result = module.Create(new ImportBag());

        Dictionary<string, FloorCreationRequest> floors = model.Floors.ToDictionary(f => f.Request.Id, f => f.Request);
        FloorCreationRequest room = floors["RF-7"];
        Assert.Single(room.Boundary.Holes);   // the border's outline; the middle is cut from the border
        Assert.Equal(8500 * 5400 - 4375 * 2300, room.Boundary.Area, 0);
        Assert.Equal("201 Bedroom 1", room.Comment);
        Assert.All(floors.Values.Where(f => f.Id.StartsWith("Z", StringComparison.Ordinal)),
            z => Assert.Equal("201 Bedroom 1 - xx", z.Comment));
        Assert.Equal(2, floors.Keys.Count(k => k.StartsWith("Z", StringComparison.Ordinal)));
        Assert.Equal("LAMINATE / CARPET / MARBLE", rooms.Descriptions["7"].FinishCode);
        Assert.Contains(result.Sections, s => s.Title == "Floor zones" && s.Count == 2);
    }

    [Fact]
    public void Comment_NumberNameAndZone()
    {
        Assert.Equal("103 Bedroom", FloorCreationRequestFactory.Comment("103", "Bedroom"));
        Assert.Equal("103 Bedroom - Border", FloorCreationRequestFactory.Comment("103", "Bedroom", "Border"));
        Assert.Equal("Border", FloorCreationRequestFactory.Comment("", null, "Border"));
        Assert.Null(FloorCreationRequestFactory.Comment(null, " "));
    }
}
