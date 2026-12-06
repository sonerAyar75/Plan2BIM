namespace Plan2BIM.Core.Floors;

/// <summary>
/// A closed outline on a fill layer (<c>FLOOR-FILL-&lt;code&gt;</c>, for example <c>FLOOR-FILL-BRICK</c>):
/// the body of a raised floor built on the slab, of that material (see <see cref="RaisedFloorPlanner"/>).
/// </summary>
/// <param name="Handle">Drawing handle of the outline.</param>
/// <param name="SourceLayer">Source layer name.</param>
/// <param name="Code">Material code from the layer name (<c>BRICK</c>); <c>FILL</c> for a bare <c>FLOOR-FILL</c>.</param>
/// <param name="Loop">The outline.</param>
public sealed record class FloorFillOutline(string Handle, string SourceLayer, string Code, FloorLoop Loop);
