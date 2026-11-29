namespace DxfToRevit.Core.Floors;

/// <summary>
/// A cladding along the outer edges of a floor, hanging down from its top: the side cladding of a
/// raised floor under its top finish (see <see cref="RaisedFloorPlanner"/>). In Revit it is a slab
/// edge with a rectangular profile.
/// </summary>
/// <param name="Code">Material code, from the cladding's layer (<c>MARBLE</c>).</param>
/// <param name="TemplateTypeKey">Floor type whose finish material the cladding takes (the finish type map's template of the code); <c>null</c> for the default type.</param>
/// <param name="ThicknessMm">Cladding thickness, from its layer.</param>
/// <param name="TopBelowFloorTopMm">From the floor's top down to the cladding's top: the top finish's thickness.</param>
/// <param name="HeightMm">Cladding height: from under the top finish down to the finished floor around.</param>
/// <param name="InsetMm">From the floor's edge in to the cladding's outer face: the top's overhang.</param>
/// <param name="SourceLayer">Source layer of the cladding outline.</param>
public sealed record class FloorEdgeCladding(
    string Code,
    string? TemplateTypeKey,
    double ThicknessMm,
    double TopBelowFloorTopMm,
    double HeightMm,
    double InsetMm,
    string SourceLayer);
