namespace DxfToRevit.Revit.Floors;

/// <summary>A floor's edge cladding converted to feet, for the slab edge the Revit floor writer adds.</summary>
/// <param name="Code">Material code (<c>MARBLE</c>).</param>
/// <param name="TemplateTypeKey">Floor type whose finish material the cladding takes; <c>null</c> for the default.</param>
/// <param name="ThicknessFeet">Cladding thickness.</param>
/// <param name="TopBelowFloorTopFeet">From the floor's top down to the cladding's top.</param>
/// <param name="HeightFeet">Cladding height.</param>
/// <param name="InsetFeet">From the floor's edge in to the cladding's outer face.</param>
/// <param name="ThicknessMm">Cladding thickness in millimetres, for the names.</param>
/// <param name="HeightMm">Cladding height in millimetres, for the names.</param>
public sealed record class FloorEdgeCladdingArgs(
    string Code,
    string? TemplateTypeKey,
    double ThicknessFeet,
    double TopBelowFloorTopFeet,
    double HeightFeet,
    double InsetFeet,
    double ThicknessMm,
    double HeightMm);
