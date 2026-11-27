using DxfToRevit.Core.Import;

namespace DxfToRevit.Core.Walls;

/// <summary>How walls are imported; set by the host in <see cref="ImportPlanContext.Options"/>.</summary>
/// <param name="SlabAboveMm">
/// Thickness of the slab of the top level, in millimetres: walls bound to that level end under it.
/// <c>null</c> takes the thickest slab of the drawing (<see cref="WallImportModule.SlabAboveMm"/>).
/// </param>
public sealed record class WallImportOptions(double? SlabAboveMm = null);
