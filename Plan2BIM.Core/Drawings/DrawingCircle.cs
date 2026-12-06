using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Drawings;

/// <summary>A circle.</summary>
/// <param name="Handle">Handle of the entity in the drawing.</param>
/// <param name="Layer">Layer name.</param>
/// <param name="Facing">How the entity lies in the plan.</param>
/// <param name="Center">Centre (world XY).</param>
/// <param name="Radius">Radius.</param>
/// <param name="IsVisible">
/// Whether the circle is shown; in a dynamic block, a circle hidden by the current visibility
/// state is not.
/// </param>
public sealed record class DrawingCircle(string Handle, string Layer, PlanFacing Facing, Vector2 Center, double Radius, bool IsVisible = true)
    : DrawingEntity(Handle, Layer, Facing)
{
    /// <inheritdoc />
    public override DrawingEntity Place(PlanTransform placement) => this with { Center = placement.Apply(Center) };

    /// <inheritdoc />
    public override DrawingEntity Scale(double factor) => this with { Center = Center * factor, Radius = Radius * factor };
}
