using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Drawings;

/// <summary>A single-line or multiline text, as plain text.</summary>
/// <param name="Handle">Handle of the entity in the drawing.</param>
/// <param name="Layer">Layer name.</param>
/// <param name="Facing">How the entity lies in the plan.</param>
/// <param name="Position">Insertion point (world XY).</param>
/// <param name="Value">The text; formatting codes of a multiline text removed.</param>
public sealed record class DrawingText(string Handle, string Layer, PlanFacing Facing, Vector2 Position, string Value)
    : DrawingEntity(Handle, Layer, Facing)
{
    /// <inheritdoc />
    public override DrawingEntity Place(PlanTransform placement) => this with { Position = placement.Apply(Position) };

    /// <inheritdoc />
    public override DrawingEntity Scale(double factor) => this with { Position = Position * factor };
}
