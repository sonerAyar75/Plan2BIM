using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.InMemory;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Tests.Floors;

/// <summary>Floor types, the finish type map, the requests, their checks and the matching of existing floors.</summary>
public sealed class FloorCreationTests
{
    private static FloorBoundary Square(double x, double y, double size) => new(new FloorLoop(new[]
    {
        new Vector2(x, y), new Vector2(x + size, y), new Vector2(x + size, y + size), new Vector2(x, y + size)
    }));

    private static FloorInterpretation Interpretation(double finishMm = 20) => new(
        new[] { new SlabModel("S001", "FLOOR-STRUCTURAL-15", "A1", Square(0, 0, 10000), 150) },
        new[]
        {
            new FloorFinishPlan(
                new FloorFinishModel("F001", "FLOOR-FINISH-CARPET-2", "B1", Square(0, 0, 4000), "CARPET", finishMm),
                new FloorBuildUpCalculator(70).ForFinish(finishMm))
        },
        Array.Empty<FloorIssue>());

    private static FloorCreationRequest Request(FloorLayerKind kind = FloorLayerKind.Slab, double size = 4000) =>
        new("S001", kind, Square(0, 0, size), FloorTypeProperties.Slab(null, 150), "Level 1", -70);

    [Fact]
    public void SlabType_HasOneStructureLayer()
    {
        FloorTypeProperties type = FloorTypeProperties.Slab("Generic 300mm", 150);

        FloorTypeLayer layer = Assert.Single(type.Layers);
        Assert.Equal(FloorTypeLayerRole.Structure, layer.Role);
        Assert.Equal(150, type.TotalThicknessMm);
        Assert.Equal("Generic 300mm", type.TemplateTypeKey);
        Assert.Null(type.FinishCode);
    }

    [Fact]
    public void FinishType_FinishOnTopOfScreed_NoScreedLayerWithoutScreed()
    {
        var buildUp = new FloorBuildUpCalculator(70);

        FloorTypeProperties carpet = FloorTypeProperties.Finish(null, "CARPET", buildUp.ForFinish(20));
        Assert.Equal(new[] { FloorTypeLayerRole.Finish, FloorTypeLayerRole.Screed }, carpet.Layers.Select(l => l.Role));
        Assert.Equal(20, carpet.ThicknessOf(FloorTypeLayerRole.Finish));
        Assert.Equal(50, carpet.ThicknessOf(FloorTypeLayerRole.Screed));
        Assert.Equal(70, carpet.TotalThicknessMm);
        Assert.Equal("CARPET", carpet.FinishCode);

        FloorTypeProperties stone = FloorTypeProperties.Finish(null, "STONE", buildUp.ForFinish(70));
        Assert.Equal(FloorTypeLayerRole.Finish, Assert.Single(stone.Layers).Role);
    }

    [Fact]
    public void FinishTypeMap_OwnRowThenDefault_CaseInsensitive()
    {
        var map = new FloorFinishTypeMap(new[]
        {
            new FloorFinishTypeMapEntry("carpet", "Carpet"),
            new FloorFinishTypeMapEntry(FloorFinishTypeMap.DefaultCode, "Generic Finish"),
            new FloorFinishTypeMapEntry("PARQUET", " ")
        });

        Assert.Equal("Carpet", map.Resolve("CARPET"));
        Assert.Equal("Generic Finish", map.Resolve("CERAMIC"));
        Assert.Equal("Generic Finish", map.Resolve("PARQUET"));
        Assert.Null(FloorFinishTypeMap.Empty.Resolve("CARPET"));
    }

    [Fact]
    public void FinishTypeMap_With_ReplacesRemovesAndKeepsRows()
    {
        var map = new FloorFinishTypeMap(new[]
        {
            new FloorFinishTypeMapEntry("CARPET", "Carpet"),
            new FloorFinishTypeMapEntry("CERAMIC", "Ceramic"),
            new FloorFinishTypeMapEntry("MARBLE", "Marble")
        });

        FloorFinishTypeMap changed = map.With(new Dictionary<string, string?>
        {
            ["carpet"] = "Carpet 2",
            ["CERAMIC"] = null
        });

        Assert.Equal("Carpet 2", changed.Resolve("CARPET"));
        Assert.Null(changed.Resolve("CERAMIC"));
        Assert.Equal("Marble", changed.Resolve("MARBLE"));
    }

    [Fact]
    public void Settings_ToOptions_CentimetresToMillimetres()
    {
        var settings = new FloorImportSettings { BuildUpDepthCm = 8.5, MinScreedCm = 4, SlabTypeKey = " " };

        FloorImportOptions options = settings.ToOptions();

        Assert.Equal(85, options.BuildUpDepthMm, 6);
        Assert.Equal(40, options.MinScreedMm, 6);
        Assert.Null(options.SlabTypeKey);
        Assert.Equal(70, new FloorImportSettings().ToOptions().BuildUpDepthMm, 6);
    }

    [Fact]
    public void Factory_SlabAtLevel_FinishOnFinishedFloor_TypesFromOptions()
    {
        var options = new FloorImportOptions
        {
            SlabTypeKey = "Concrete",
            FinishTypeMap = new FloorFinishTypeMap(new[] { new FloorFinishTypeMapEntry("CARPET", "Carpet") })
        };

        IReadOnlyList<FloorCreationRequest> requests =
            new FloorCreationRequestFactory(ImportSessionOptions.ForLevel("Level 2"), options).FromInterpretation(Interpretation());

        Assert.Equal(2, requests.Count);
        FloorCreationRequest slab = requests[0];
        Assert.Equal(FloorLayerKind.Slab, slab.Kind);
        Assert.True(slab.IsStructural);
        Assert.Equal(0, slab.TopOffsetMm, 6);
        Assert.Equal("Level 2", slab.LevelName);
        Assert.Equal("Concrete", slab.Type.TemplateTypeKey);
        Assert.Equal(150, slab.Type.TotalThicknessMm);
        Assert.Equal("A1", slab.SourceHandle);

        FloorCreationRequest finish = requests[1];
        Assert.False(finish.IsStructural);
        Assert.Equal(70, finish.TopOffsetMm, 6);
        Assert.Equal("Carpet", finish.Type.TemplateTypeKey);
        Assert.Equal(50, finish.Type.ThicknessOf(FloorTypeLayerRole.Screed), 6);
    }

    [Fact]
    public void Validator_SmallFloorOrThinLayer_Fails()
    {
        var validator = new FloorCreationValidator();

        Assert.Null(validator.Validate(Request()));
        Assert.Contains("area", validator.Validate(Request(size: 50)));

        var thin = new FloorCreationRequest("F001", FloorLayerKind.Finish, Square(0, 0, 4000),
            new FloorTypeProperties(null, new[]
            {
                new FloorTypeLayer(FloorTypeLayerRole.Finish, 10), new FloorTypeLayer(FloorTypeLayerRole.Screed, 0.5)
            }, "CARPET"));
        Assert.Contains("screed", validator.Validate(thin));
    }

    [Fact]
    public void Service_WithoutFloorCreator_Fails_WithCreator_Creates()
    {
        var model = new InMemoryBuildingModel();
        FloorCreationRequest[] requests = { Request(), Request(size: 50) };

        FloorCreationResult missing = Assert.Single(
            new BuildingModelService(new InMemoryWallCreator(model)).CreateFloors(new[] { Request() }));
        Assert.False(missing.Success);

        IReadOnlyList<FloorCreationResult> results =
            new BuildingModelService(new InMemoryWallCreator(model), floorCreator: new InMemoryFloorCreator(model))
                .CreateFloors(requests);
        Assert.Equal(2, results.Count);
        Assert.False(results[0].Success);
        Assert.True(results[1].Success);
        Assert.Equal("FL-0001", Assert.Single(model.Floors).HostElementId);
    }

    [Fact]
    public void Matcher_FindFloor_SameKindLevelCentroidAndArea()
    {
        FloorCreationRequest request = Request();
        ExistingElementMatcher Matcher(params ExistingFloor[] floors) => new(new ExistingElements(
            Array.Empty<ExistingWall>(), Array.Empty<ExistingColumn>(), Array.Empty<ExistingOpening>(), floors));

        Assert.Equal("1", Matcher(new ExistingFloor("1", "level 1", true, new Vector2(2003, 1998), 16_100_000)).FindFloor(request));
        Assert.Null(Matcher(new ExistingFloor("2", "Level 1", false, new Vector2(2000, 2000), 16_000_000)).FindFloor(request));
        Assert.Null(Matcher(new ExistingFloor("3", "Level 2", true, new Vector2(2000, 2000), 16_000_000)).FindFloor(request));
        Assert.Null(Matcher(new ExistingFloor("4", "Level 1", true, new Vector2(2000, 2000), 12_000_000)).FindFloor(request));
        Assert.Null(Matcher(new ExistingFloor("5", "Level 1", true, new Vector2(2100, 2000), 16_000_000)).FindFloor(request));
    }
}
