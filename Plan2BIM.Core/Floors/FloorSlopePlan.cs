using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// A sloped area found by <see cref="FloorSlopePlanner"/>, such as a shower: its edges at one level,
/// falling along its creases to a drain.
/// </summary>
/// <param name="Area">The area's outline.</param>
/// <param name="Drain">The drain: a linear drain's outline, or a point drain's circle.</param>
/// <param name="DrainPoints">The drain's low points: a linear drain's corners, or a point drain's centre.</param>
/// <param name="Creases">The creases, each from an edge corner down to a drain point.</param>
/// <param name="EdgeOffsetMm">
/// Level of the edges against the storey's finished floor, from the level marks in the area outside
/// the drain; <c>null</c> without one, when the edges take the level of the room around.
/// </param>
/// <param name="DrainOffsetMm">Level of the drain against the storey's finished floor, from its level mark.</param>
/// <param name="Label">The label standing in the area, which gives its finish and name; <c>null</c> without one.</param>
public sealed record class FloorSlopePlan(
    FloorSlopeOutline Area,
    FloorSlopeOutline Drain,
    IReadOnlyList<Vector2> DrainPoints,
    IReadOnlyList<(Vector2 From, Vector2 To)> Creases,
    double? EdgeOffsetMm,
    double DrainOffsetMm,
    RoomFinishLabel? Label)
{
    /// <summary>Name for messages, the summary and the comment: the label's text, or <c>Slope</c>.</summary>
    public string Name => Label is { RoomName.Length: > 0 } label ? label.RoomName : "Slope";

    /// <summary>The slopes along the creases, in per cent, for a fall from the edges to the drain.</summary>
    /// <param name="fallMm">How far the drain lies below the edges, in millimetres.</param>
    public IReadOnlyList<double> SlopesPercent(double fallMm) =>
        Creases.Select(c => fallMm / Vector2.Distance(c.From, c.To) * 100.0).ToList();
}
