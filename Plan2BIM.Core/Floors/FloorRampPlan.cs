using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// A ramp found by <see cref="FloorRampPlanner"/>: a plane rising along its running line from its
/// low end to its high end.
/// </summary>
/// <param name="Area">The ramp's outline (the edges of its finished surface).</param>
/// <param name="Low">The low end of the running line.</param>
/// <param name="High">The high end of the running line.</param>
/// <param name="LowOffsetMm">Finished floor at the low end against the storey's, from its level mark.</param>
/// <param name="HighOffsetMm">Finished floor at the high end against the storey's, from its level mark.</param>
/// <param name="Label">The label standing on the ramp, which gives its finish and name; <c>null</c> without one.</param>
/// <param name="Body">The slab under it, which slopes with it; <c>null</c> without one.</param>
/// <param name="Fill">The fill outline under it; <c>null</c> without one.</param>
/// <param name="WidthMm">The ramp's width across its running line.</param>
public sealed record class FloorRampPlan(
    FloorSlopeOutline Area,
    Vector2 Low,
    Vector2 High,
    double LowOffsetMm,
    double HighOffsetMm,
    RoomFinishLabel? Label,
    SlabModel? Body,
    FloorFillOutline? Fill,
    double WidthMm)
{
    /// <summary>Name for messages, the summary and the comment: the label's text, or <c>Ramp</c>.</summary>
    public string Name => Label is { RoomName.Length: > 0 } label ? label.RoomName : "Ramp";

    /// <summary>Length of the running line, in millimetres.</summary>
    public double LengthMm => Vector2.Distance(Low, High);

    /// <summary>How far the high end lies above the low end, in millimetres.</summary>
    public double RiseMm => HighOffsetMm - LowOffsetMm;

    /// <summary>Rise over length, as a ratio (0.064 for 6.4 %).</summary>
    public double Ratio => RiseMm / LengthMm;

    /// <summary>The slope in per cent.</summary>
    public double SlopePercent => Ratio * 100.0;

    /// <summary>The finished floor at a point against the storey's: the plane through the running line.</summary>
    /// <param name="point">Point in the plan, in millimetres.</param>
    public double OffsetAt(Vector2 point)
    {
        Vector2 direction = Vector2.Normalize(High - Low);
        double along = Vector2.DotProduct(point - Low, direction);
        return LowOffsetMm + along * Ratio;
    }
}
