using Plan2BIM.Core.Import;

namespace Plan2BIM.Core.Openings;

/// <summary>How doors and windows are imported; set by the host in <see cref="ImportPlanContext.Options"/>.</summary>
/// <param name="TypeMap">Drawing <c>TYPE</c> code → Revit type.</param>
/// <param name="FinishedFloorMm">
/// Height of the finished floor above the level (the slab top), in millimetres: doors stand on it
/// and sill heights are measured from it.
/// </param>
public sealed record class OpeningImportOptions(OpeningTypeMap TypeMap, double FinishedFloorMm = 0);
