using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Drawings;

/// <summary>An attribute of a block reference.</summary>
/// <param name="Tag">Attribute tag.</param>
/// <param name="Value">Attribute value.</param>
public sealed record class DrawingAttribute(string Tag, string Value);

/// <summary>A block reference (insert).</summary>
/// <param name="Handle">Handle of the entity in the drawing.</param>
/// <param name="Layer">Layer name.</param>
/// <param name="Facing">How the entity lies in the plan.</param>
/// <param name="BlockName">
/// Name of the block; for a stretched dynamic block, the name of the dynamic block
/// (<c>door</c>), not of its anonymous copy (<c>*U12</c>).
/// </param>
/// <param name="Position">Insertion point (world XY).</param>
/// <param name="RotationDegrees">Rotation about the normal, in degrees.</param>
/// <param name="ScaleX">Scale along the block's X axis; negative when mirrored.</param>
/// <param name="ScaleY">Scale along the block's Y axis; negative when mirrored.</param>
/// <param name="Attributes">Attributes in the order of the drawing.</param>
/// <param name="Block">The block definition; <c>null</c> when the drawing lacks it.</param>
public sealed record class DrawingBlockReference(
    string Handle,
    string Layer,
    PlanFacing Facing,
    string BlockName,
    Vector2 Position,
    double RotationDegrees,
    double ScaleX,
    double ScaleY,
    IReadOnlyList<DrawingAttribute> Attributes,
    DrawingBlock? Block)
    : DrawingEntity(Handle, Layer, Facing)
{
    /// <summary>
    /// A point of the block (block coordinates) in world XY, for a reference seen from above:
    /// relative to the block origin, scaled (with mirroring), rotated and moved to the insertion point.
    /// </summary>
    /// <param name="local">Point in block coordinates.</param>
    public Vector2 ToWorld(Vector2 local)
    {
        Vector2 origin = Block?.Origin ?? Vector2.Zero;
        double x = (local.X - origin.X) * ScaleX;
        double y = (local.Y - origin.Y) * ScaleY;
        double angle = RotationDegrees * Math.PI / 180.0;
        double cos = Math.Cos(angle), sin = Math.Sin(angle);
        return new Vector2(Position.X + x * cos - y * sin, Position.Y + x * sin + y * cos);
    }

    /// <inheritdoc />
    /// <remarks>
    /// The rotation is about the normal, so seen from below the placement turns the reference the
    /// other way.
    /// </remarks>
    public override DrawingEntity Place(PlanTransform placement)
    {
        double degrees = placement.AngleRadians * 180.0 / Math.PI;
        return this with
        {
            Position = placement.Apply(Position),
            RotationDegrees = Facing == PlanFacing.Down ? RotationDegrees - degrees : RotationDegrees + degrees
        };
    }

    /// <inheritdoc />
    /// <remarks>
    /// The block definition stays in its own units: the reference scales it, so its scale factors
    /// grow with the drawing. Attribute values are text and stay as they are.
    /// </remarks>
    public override DrawingEntity Scale(double factor) =>
        this with { Position = Position * factor, ScaleX = ScaleX * factor, ScaleY = ScaleY * factor };
}
