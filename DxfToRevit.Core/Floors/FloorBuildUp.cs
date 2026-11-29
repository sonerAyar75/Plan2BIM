namespace DxfToRevit.Core.Floors;

/// <summary>
/// The layers above the slab of one finish: screed and finish, which become one Revit floor on the
/// slab, whose top is the finished floor. Worked out by <see cref="FloorBuildUpCalculator"/>.
/// </summary>
/// <param name="BuildUpDepthMm">Storey build-up: slab top to finished floor, in millimetres.</param>
/// <param name="FinishThicknessMm">Finish thickness in millimetres.</param>
/// <param name="ScreedThicknessMm">Screed thickness: build-up plus level offset, less the slab offset and the finish (negative when the finish does not fit).</param>
public sealed record class FloorBuildUp(double BuildUpDepthMm, double FinishThicknessMm, double ScreedThicknessMm)
{
    /// <summary>
    /// How far the area lies above (positive) or below (negative) the finished floor of the storey,
    /// from its level mark, in millimetres; 0 for most areas.
    /// </summary>
    public double LevelOffsetMm { get; init; }

    /// <summary>
    /// Offset of the slab top under the finish from the level, in millimetres: 0 on the slab of the
    /// storey, the drop (negative) or rise of a slab step (<see cref="SlabStepPlanner"/>).
    /// </summary>
    public double SlabOffsetMm { get; init; }

    /// <summary>Offset of the finish top from the level (the slab top), in millimetres: build-up plus level offset.</summary>
    public double TopOffsetMm => BuildUpDepthMm + LevelOffsetMm;

    /// <summary>Thickness of the screed and finish floor (equals the build-up when the finish fits).</summary>
    public double TotalThicknessMm => FinishThicknessMm + Math.Max(0, ScreedThicknessMm);

    /// <summary>Whether a screed layer is left under the finish.</summary>
    public bool HasScreed => ScreedThicknessMm > Tolerance;

    /// <summary>Whether the finish fits into the build-up (the screed is not negative).</summary>
    public bool Fits => ScreedThicknessMm >= -Tolerance;

    /// <summary>Tolerance of the thickness comparisons, in millimetres.</summary>
    private const double Tolerance = 1e-6;
}
