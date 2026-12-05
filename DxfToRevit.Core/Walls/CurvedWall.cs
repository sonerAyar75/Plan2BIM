using DxfToRevit.Core.Geometry;

namespace DxfToRevit.Core.Walls;

/// <summary>A curved wall: its centre line arc, thickness and layer.</summary>
/// <param name="CenterArc">The arc between the two faces.</param>
/// <param name="ThicknessMm">Wall thickness, from the layer.</param>
/// <param name="LayerName">Source wall layer.</param>
public sealed record class CurvedWall(Arc2D CenterArc, double ThicknessMm, string LayerName);
