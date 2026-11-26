using DxfToRevit.Core.Composition;
using DxfToRevit.Core.Dxf;
using DxfToRevit.Core.Floors;
using DxfToRevit.Core.Import;
using DxfToRevit.Core.InMemory;
using DxfToRevit.Core.Walls;
using Microsoft.Extensions.DependencyInjection;
using netDxf;

namespace DxfToRevit.Tests.Composition;

/// <summary>
/// DI registrations: the pipeline resolves and the in-memory building host works.
/// </summary>
public sealed class ServiceCollectionExtensionsTests
{
    /// <summary>AddDxfToRevitCore → DxfCenterLinePipeline can be resolved.</summary>
    [Fact]
    public void AddDxfToRevitCore_ResolvesPipeline()
    {
        var services = new ServiceCollection();
        services.AddDxfToRevitCore();
        using var sp = services.BuildServiceProvider();

        var pipeline = sp.GetRequiredService<DxfCenterLinePipeline>();
        Assert.NotNull(pipeline);
    }

    /// <summary>
    /// InMemory host: the resolved IWallCreator writes to the shared model.
    /// </summary>
    [Fact]
    public void AddBuildingInMemory_WallCreator_WritesToSharedModel()
    {
        var services = new ServiceCollection();
        services.AddDxfToRevitCore();
        services.AddDxfToRevitBuildingInMemory();
        using var sp = services.BuildServiceProvider();

        var model = sp.GetRequiredService<InMemoryBuildingModel>();
        var walls = sp.GetRequiredService<IWallCreator>();
        var result = walls.CreateWall(
            new WallCreationRequest("W1", new Vector2(0, 0), new Vector2(100, 0), 200));

        Assert.True(result.Success);
        Assert.Single(model.Walls);
    }

    /// <summary>InMemory host: the service resolved by DI creates floors in the shared model.</summary>
    [Fact]
    public void AddBuildingInMemory_ServiceCreatesFloors()
    {
        var services = new ServiceCollection();
        services.AddDxfToRevitCore();
        services.AddDxfToRevitBuildingInMemory();
        using var sp = services.BuildServiceProvider();

        var model = sp.GetRequiredService<InMemoryBuildingModel>();
        var floor = new FloorLoop(new[] { new Vector2(0, 0), new Vector2(1000, 0), new Vector2(1000, 1000), new Vector2(0, 1000) });
        var results = sp.GetRequiredService<BuildingModelService>().CreateFloors(new[]
        {
            new FloorCreationRequest("S001", FloorLayerKind.Slab, new FloorBoundary(floor), FloorTypeProperties.Slab(null, 150))
        });

        Assert.True(Assert.Single(results).Success);
        Assert.Single(model.Floors);
    }
}
