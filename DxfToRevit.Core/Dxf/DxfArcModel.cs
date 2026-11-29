using DxfToRevit.Core.Geometry;

namespace DxfToRevit.Core.Dxf;

/// <summary>An arc or circle read from a DXF file, in the plan, with its source layer and handle.</summary>
/// <param name="Geometry">The arc (a full circle for a CIRCLE).</param>
/// <param name="LayerName">Source layer name.</param>
/// <param name="Handle">DXF handle of the entity.</param>
public sealed record class DxfArcModel(Arc2D Geometry, string LayerName, string Handle);
