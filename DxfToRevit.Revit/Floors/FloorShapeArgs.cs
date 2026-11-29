namespace DxfToRevit.Revit.Floors;

/// <summary>The shape of a sloped floor converted to feet, for the shape editing of the Revit floor writer.</summary>
/// <param name="LowPoints">The drain's points (x, y).</param>
/// <param name="FallFeet">How far the low points lie below the floor's top.</param>
/// <param name="SplitLines">Creases between points (x, y) of the outline and the low points.</param>
/// <param name="EdgeOffsets">Outline points (x, y) moved off the top (negative down); for a top sloping over a flat bottom.</param>
public sealed record class FloorShapeArgs(
    IReadOnlyList<(double X, double Y)> LowPoints,
    double FallFeet,
    IReadOnlyList<((double X, double Y) From, (double X, double Y) To)> SplitLines,
    IReadOnlyList<((double X, double Y) Point, double OffsetFeet)>? EdgeOffsets = null);
