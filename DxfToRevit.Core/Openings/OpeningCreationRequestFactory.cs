using DxfToRevit.Core.Import;
using DxfToRevit.Core.Walls;

namespace DxfToRevit.Core.Openings;

/// <summary>
/// Converts interpreted openings into <see cref="OpeningCreationRequest"/>s: resolves the Revit type
/// from the type map, links each opening to the request id of its host wall and applies the
/// session's level.
/// </summary>
/// <remarks>
/// The level is the slab top and the finished floor lies <c>finishedFloorMm</c> above it. Doors
/// stand on the finished floor and window sills are measured from it, so both are raised by that
/// height. An empty opening without a sill is a passage: it starts at the slab, where the screed
/// runs through, and keeps its height above the finished floor.
/// </remarks>
public sealed class OpeningCreationRequestFactory
{
    private readonly ImportSessionOptions _session;
    private readonly OpeningTypeMap _typeMap;
    private readonly double _finishedFloorMm;

    /// <summary>Creates the factory.</summary>
    /// <param name="session">Import policy (base level); default options when <c>null</c>.</param>
    /// <param name="typeMap">Type code → Revit type map; empty when <c>null</c>.</param>
    /// <param name="finishedFloorMm">Height of the finished floor above the level, in millimetres (0 or more).</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="finishedFloorMm"/> is negative or not a number.</exception>
    public OpeningCreationRequestFactory(
        ImportSessionOptions? session = null, OpeningTypeMap? typeMap = null, double finishedFloorMm = 0)
    {
        if (!(finishedFloorMm >= 0))
            throw new ArgumentOutOfRangeException(nameof(finishedFloorMm));

        _session = session ?? new ImportSessionOptions();
        _typeMap = typeMap ?? OpeningTypeMap.Empty;
        _finishedFloorMm = finishedFloorMm;
    }

    /// <summary>Creates one request per opening.</summary>
    /// <param name="openings">Openings produced by the pipeline.</param>
    /// <returns>Requests in the same order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="openings"/> is <c>null</c>.</exception>
    public IReadOnlyList<OpeningCreationRequest> FromOpeningModels(IEnumerable<OpeningModel> openings)
    {
        ArgumentNullException.ThrowIfNull(openings);

        // Openings sit on the base level; the wall's base offset does not move the sill.
        var placement = new ElementPlacement(levelName: _session.BaseLevelName);

        return openings.Select(o =>
        {
            OpeningDefinition def = o.Definition;
            string? typeKey = def.CreationMode == OpeningCreationMode.HostedFamily
                ? _typeMap.Resolve(def.Category, o.Attributes.TypeCode)
                : null;
            (double sillMm, double heightMm) = Heights(def.Category, o.Attributes);

            return new OpeningCreationRequest(
                id: o.Id,
                category: def.Category,
                creationMode: def.CreationMode,
                typeKey: typeKey,
                typeCode: o.Attributes.TypeCode,
                hostWallRequestId: WallCreationRequestFactory.WallIdForIndex(o.Placement.HostWallIndex),
                locationMm: o.Placement.CenterOnWallMm,
                wallDirection: o.Placement.WallDirection,
                widthMm: o.Placement.WidthMm,
                heightMm: heightMm,
                sillHeightMm: sillMm,
                handing: o.Handing,
                placement: placement,
                sourceHandle: o.Marker.Handle,
                openBelowMm: def.Category == OpeningCategory.Door ? sillMm : 0);
        }).ToList();
    }

    /// <summary>Sill above the level and height of an opening, from its heights above the finished floor.</summary>
    private (double SillMm, double HeightMm) Heights(OpeningCategory category, OpeningAttributes attributes)
    {
        if (category == OpeningCategory.EmptyOpening && attributes.SillHeightMm <= 0)
            return (0, attributes.HeightMm + _finishedFloorMm);

        return (attributes.SillHeightMm + _finishedFloorMm, attributes.HeightMm);
    }
}
