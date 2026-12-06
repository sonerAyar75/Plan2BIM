using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// A line on a room separation layer (for example <c>ROOM-SEPARATION</c>): it closes a room where
/// there is no wall, such as between an open kitchen and the living room. In Revit it becomes a
/// room separation line.
/// </summary>
/// <param name="Handle">Drawing handle of the line or polyline.</param>
/// <param name="StartMm">Start point in the plan, in millimetres.</param>
/// <param name="EndMm">End point in the plan, in millimetres.</param>
public sealed record class RoomSeparationLine(string Handle, Vector2 StartMm, Vector2 EndMm)
{
    /// <summary>Length in millimetres.</summary>
    public double LengthMm => Vector2.Distance(StartMm, EndMm);
}
