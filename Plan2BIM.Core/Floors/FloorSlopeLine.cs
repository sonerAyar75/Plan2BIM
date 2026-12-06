using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// A line on the slope layer (<c>FLOOR-SLOPE</c>): a crease of a sloped area, from its edge down to
/// its drain (see <see cref="FloorSlopePlanner"/>).
/// </summary>
/// <param name="Handle">Drawing handle of the line or polyline.</param>
/// <param name="Start">Start point in millimetres.</param>
/// <param name="End">End point in millimetres.</param>
public sealed record class FloorSlopeLine(string Handle, Vector2 Start, Vector2 End);
