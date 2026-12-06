using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// A closed outline on the slope layer (<c>FLOOR-SLOPE</c>): a sloped area such as a shower, or the
/// drain inside one (see <see cref="FloorSlopePlanner"/>).
/// </summary>
/// <param name="Handle">Drawing handle of the outline.</param>
/// <param name="SourceLayer">Source layer name.</param>
/// <param name="Loop">The outline.</param>
/// <param name="Center">The centre of a circle (a point drain); <c>null</c> for a polyline.</param>
public sealed record class FloorSlopeOutline(string Handle, string SourceLayer, FloorLoop Loop, Vector2? Center = null);
