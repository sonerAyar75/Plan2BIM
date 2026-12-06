using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// A floor sloping as a plane (a ramp): it rises from the arrow's tail to its head by the ratio;
/// the floor's top offset is its height at the tail. In Revit it is the floor's slope arrow.
/// </summary>
/// <param name="Tail">The low end, in millimetres.</param>
/// <param name="Head">The high end, in millimetres.</param>
/// <param name="Ratio">Rise over run (0.064 for 6.4 %).</param>
public sealed record class FloorSlopeArrow(Vector2 Tail, Vector2 Head, double Ratio);
