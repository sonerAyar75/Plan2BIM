using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// A level mark: a block (or a text) on a level mark layer such as <c>FLOOR-LEVEL</c> whose
/// attribute gives the finished floor level of the area it stands in, in metres, for example
/// <c>±0.00</c>, <c>+0.30</c> or <c>-0.30</c>. Marks give the deliberate level changes of a storey
/// (steps, raised or sunken areas); finishes of different thickness on one level need none, their
/// screed takes up the difference.
/// </summary>
/// <param name="Id">Identifier (for example <c>L001</c>).</param>
/// <param name="SourceLayer">Source layer name.</param>
/// <param name="Handle">Drawing handle of the block reference or text.</param>
/// <param name="PositionMm">Insertion point in the plan, in millimetres.</param>
/// <param name="ElevationMm">The level given by the mark, in millimetres (<c>+0.30</c> is 300).</param>
/// <param name="Text">The level as written in the drawing.</param>
public sealed record class LevelMark(
    string Id,
    string SourceLayer,
    string Handle,
    Vector2 PositionMm,
    double ElevationMm,
    string Text);
