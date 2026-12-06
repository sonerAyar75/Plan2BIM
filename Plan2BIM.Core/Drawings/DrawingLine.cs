using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Drawings;

/// <summary>A straight line.</summary>
/// <param name="Handle">Handle of the entity in the drawing.</param>
/// <param name="Layer">Layer name.</param>
/// <param name="Facing">How the entity lies in the plan.</param>
/// <param name="Start">Start point (world XY).</param>
/// <param name="End">End point (world XY).</param>
public sealed record class DrawingLine(string Handle, string Layer, PlanFacing Facing, Vector2 Start, Vector2 End)
    : DrawingEntity(Handle, Layer, Facing)
{
    /// <inheritdoc />
    public override DrawingEntity Place(PlanTransform placement) =>
        this with { Start = placement.Apply(Start), End = placement.Apply(End) };

    /// <inheritdoc />
    public override DrawingEntity Scale(double factor) => this with { Start = Start * factor, End = End * factor };
}
