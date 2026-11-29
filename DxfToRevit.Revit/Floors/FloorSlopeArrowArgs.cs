namespace DxfToRevit.Revit.Floors;

/// <summary>A floor's slope arrow in feet: from its tail (the low end) to its head, rising by the ratio.</summary>
/// <param name="TailX">Tail x.</param>
/// <param name="TailY">Tail y.</param>
/// <param name="HeadX">Head x.</param>
/// <param name="HeadY">Head y.</param>
/// <param name="Ratio">Rise over run.</param>
public sealed record class FloorSlopeArrowArgs(double TailX, double TailY, double HeadX, double HeadY, double Ratio);
