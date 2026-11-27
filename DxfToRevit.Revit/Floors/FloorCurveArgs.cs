namespace DxfToRevit.Revit.Floors;

/// <summary>
/// One edge of a floor outline in feet: a line, or an arc through <see cref="MidXFeet"/>,
/// <see cref="MidYFeet"/>.
/// </summary>
/// <param name="StartXFeet">Start X (feet).</param>
/// <param name="StartYFeet">Start Y (feet).</param>
/// <param name="EndXFeet">End X (feet).</param>
/// <param name="EndYFeet">End Y (feet).</param>
/// <param name="MidXFeet">X of the middle of the arc (feet); <c>null</c> for a line.</param>
/// <param name="MidYFeet">Y of the middle of the arc (feet); <c>null</c> for a line.</param>
public sealed record class FloorCurveArgs(
    double StartXFeet, double StartYFeet, double EndXFeet, double EndYFeet,
    double? MidXFeet = null, double? MidYFeet = null)
{
    /// <summary>Whether the edge is an arc.</summary>
    public bool IsArc => MidXFeet.HasValue && MidYFeet.HasValue;
}
