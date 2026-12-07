using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.InMemory;
using Plan2BIM.Core.Openings;
using Plan2BIM.Core.Walls;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Plan2BIM.Core.Drawings;

namespace Plan2BIM.Core.Composition;

/// <summary>
/// Dependency injection registrations for the core library. The import policy is an
/// <see cref="ImportSessionOptions"/> singleton that the request factories consume.
/// </summary>
public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers the drawing readers, geometry services, the centre line pipeline
    /// and the request factories/validators. The <see cref="DrawingReader"/> is <see cref="DrawingReader.Default"/> unless the host registered one first. A default <see cref="ImportSessionOptions"/>
    /// is registered as well; call <see cref="AddPlan2BIMImportSession"/> afterwards to override it.
    /// </summary>
    /// <param name="services">Service collection to extend.</param>
    /// <returns>The same collection, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <c>null</c>.</exception>
    public static IServiceCollection AddPlan2BIMCore(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton(new ImportSessionOptions());
        services.TryAddSingleton(_ => DrawingReader.Default);
        services.AddTransient<PlanGeometryReader>();
        services.AddTransient<ColumnReader>();
        services.AddTransient<OpeningReader>();
        services.AddTransient<FloorReader>(_ => new FloorReader());
        services.AddTransient<OpeningRegionFilter>();
        services.AddTransient<OpeningInterpreter>();
        services.AddTransient<UnmarkedGapReporter>();
        services.AddTransient<LineClassifier>();
        services.AddTransient<LineClassificationService>();
        services.AddTransient<LineImportService>();
        services.AddTransient<WallFacePairFinder>();
        services.AddTransient<WallModelManager>();
        services.AddTransient<OpenSideCenterLineBridger>();
        services.AddTransient<WallCenterLineJunctionProcessor>();
        services.AddTransient<CollinearCenterLineMerger>(_ => new CollinearCenterLineMerger(maxGapMm: 5.0));
        services.AddTransient<WallFootprintBuilder>();
        services.AddTransient<CenterLinePipeline>();
        services.AddTransient<WallCreationRequestFactory>();
        services.AddTransient<ColumnCreationRequestFactory>();
        services.AddTransient<WallCreationValidator>();
        services.AddTransient<ColumnCreationValidator>();
        services.AddTransient<FloorCreationValidator>(_ => new FloorCreationValidator());
        services.AddTransient<BuildingExportFromDrawing>();

        return services;
    }

    /// <summary>
    /// Registers the import session (levels, height, type mapping) used by the request factories.
    /// The last registration wins, so call this after <see cref="AddPlan2BIMCore"/>.
    /// </summary>
    /// <param name="services">Service collection to extend.</param>
    /// <param name="session">Session options to use.</param>
    /// <returns>The same collection, for chaining.</returns>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public static IServiceCollection AddPlan2BIMImportSession(
        this IServiceCollection services,
        ImportSessionOptions session)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(session);
        services.AddSingleton(session);
        return services;
    }

    /// <summary>
    /// Registers the in-memory host (<see cref="InMemoryBuildingModel"/> and the in-memory wall,
    /// column, opening and floor creators) plus <see cref="BuildingModelService"/>. Useful for tests and simulations.
    /// </summary>
    /// <param name="services">Service collection to extend.</param>
    /// <returns>The same collection, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <c>null</c>.</exception>
    public static IServiceCollection AddPlan2BIMBuildingInMemory(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<InMemoryBuildingModel>();
        services.AddTransient<IWallCreator, InMemoryWallCreator>();
        services.AddTransient<IColumnCreator, InMemoryColumnCreator>();
        services.AddTransient<IOpeningCreator, InMemoryOpeningCreator>();
        services.AddTransient<IFloorCreator, InMemoryFloorCreator>();
        services.AddTransient<BuildingModelService>();

        return services;
    }
}
