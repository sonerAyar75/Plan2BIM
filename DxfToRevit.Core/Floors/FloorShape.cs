using netDxf;

namespace DxfToRevit.Core.Floors;

/// <summary>
/// The shape of a sloped floor (a shower): its outline stays at the floor's top, its low points
/// lie lower by the fall, and split lines crease its top between them. In Revit the screed layer
/// is variable, so the top slopes and the bottom stays flat.
/// </summary>
/// <param name="LowPoints">The drain's points, in millimetres.</param>
/// <param name="FallMm">How far the low points lie below the floor's top (positive).</param>
/// <param name="SplitLines">Creases from the outline's corners to the low points, and along a linear drain.</param>
public sealed record class FloorShape(
    IReadOnlyList<Vector2> LowPoints,
    double FallMm,
    IReadOnlyList<(Vector2 From, Vector2 To)> SplitLines);
