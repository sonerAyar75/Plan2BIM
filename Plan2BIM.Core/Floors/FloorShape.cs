using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// The shape of a sloped floor (a shower): its outline stays at the floor's top, its low points
/// lie lower by the fall, and split lines crease its top between them. In Revit the screed layer
/// is variable, so the top slopes and the bottom stays flat.
/// </summary>
/// <param name="LowPoints">The drain's points, in millimetres.</param>
/// <param name="FallMm">How far the low points lie below the floor's top (positive).</param>
/// <param name="SplitLines">Creases from the outline's corners to the low points, and along a linear drain.</param>
/// <param name="EdgeOffsets">Points of the outline moved off the floor's top (negative down), for a top sloping as a plane over a flat bottom (a ramp in its screed); none for a shower.</param>
public sealed record class FloorShape(
    IReadOnlyList<Vector2> LowPoints,
    double FallMm,
    IReadOnlyList<(Vector2 From, Vector2 To)> SplitLines,
    IReadOnlyList<(Vector2 Point, double OffsetMm)>? EdgeOffsets = null);
