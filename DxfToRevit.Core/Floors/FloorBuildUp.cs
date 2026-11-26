namespace DxfToRevit.Core.Floors;

/// <summary>
/// The layers above the slab of one finish: screed and finish, which become one Revit floor on the
/// slab, whose top is the finished floor. Worked out by <see cref="FloorBuildUpCalculator"/>.
/// </summary>
/// <param name="BuildUpDepthMm">Storey build-up: slab top to finished floor, in millimetres.</param>
/// <param name="FinishThicknessMm">Finish thickness in millimetres.</param>
/// <param name="ScreedThicknessMm">Screed thickness: build-up less finish (negative when the finish does not fit).</param>
public sealed record FloorBuildUp(double BuildUpDepthMm, double FinishThicknessMm, double ScreedThicknessMm)
{
    /// <summary>Thickness of the screed and finish floor (equals the build-up when the finish fits).</summary>
    public double TotalThicknessMm => FinishThicknessMm + Math.Max(0, ScreedThicknessMm);

    /// <summary>Whether a screed layer is left under the finish.</summary>
    public bool HasScreed => ScreedThicknessMm > Tolerance;

    /// <summary>Whether the finish fits into the build-up (the screed is not negative).</summary>
    public bool Fits => ScreedThicknessMm >= -Tolerance;

    /// <summary>Tolerance of the thickness comparisons, in millimetres.</summary>
    private const double Tolerance = 1e-6;
}
