using DxfToRevit.Core.Floors;

namespace DxfToRevit.Revit.Floors;

/// <summary>A floor request converted to Revit units (feet), ready for the writer.</summary>
/// <param name="RequestId">Request identifier.</param>
/// <param name="IsStructural">Whether the floor is structural.</param>
/// <param name="LevelName">Level name, or <c>null</c> for the lowest level.</param>
/// <param name="TopOffsetFeet">Offset of the floor top from the level (feet).</param>
/// <param name="Outer">Edges of the outer outline.</param>
/// <param name="Holes">Edges of each hole.</param>
/// <param name="Type">Floor type in millimetres.</param>
/// <param name="LayerName">Layer part of the name of its floor type (see <see cref="FloorTypeNaming"/>).</param>
public sealed record class FloorCreateArgs(
    string RequestId,
    bool IsStructural,
    string? LevelName,
    double TopOffsetFeet,
    IReadOnlyList<FloorCurveArgs> Outer,
    IReadOnlyList<IReadOnlyList<FloorCurveArgs>> Holes,
    FloorTypeProperties Type,
    string LayerName)
{
    /// <summary>Text for the floor's <c>Comments</c>; <c>null</c> leaves them empty.</summary>
    public string? Comment { get; init; }

    /// <summary>Cladding along the floor's outer edges (a slab edge); <c>null</c> for none.</summary>
    public FloorEdgeCladdingArgs? Cladding { get; init; }

    /// <summary>Shape of a sloped floor (a shower); <c>null</c> for a flat floor.</summary>
    public FloorShapeArgs? Shape { get; init; }

    /// <summary>Slope arrow of a floor sloping as a plane (a ramp); <c>null</c> for a level floor.</summary>
    public FloorSlopeArrowArgs? Slope { get; init; }
}
