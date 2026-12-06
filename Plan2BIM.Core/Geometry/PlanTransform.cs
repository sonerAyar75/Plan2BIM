using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using netDxf;

namespace Plan2BIM.Core.Geometry;

/// <summary>
/// Rigid placement of a drawing in the plan: a rotation about the origin followed by a
/// translation, in millimetres. It places a drawing where it is linked in the model.
/// </summary>
/// <remarks>
/// A point maps as <c>p' = R(angle) p + translation</c>. Only rotation and translation are
/// allowed: the readers measure wall thicknesses, sizes and heights in drawing millimetres, so a
/// mirrored or scaled placement would change what they read.
/// </remarks>
public sealed class PlanTransform
{
    /// <summary>The placement that leaves the drawing where it is.</summary>
    public static PlanTransform Identity { get; } = new(0, Vector2.Zero);

    /// <summary>Creates a placement.</summary>
    /// <param name="angleRadians">Rotation about the origin, counter-clockwise.</param>
    /// <param name="translationMm">Translation applied after the rotation.</param>
    public PlanTransform(double angleRadians, Vector2 translationMm)
    {
        AngleRadians = angleRadians;
        TranslationMm = translationMm;
    }

    /// <summary>Rotation about the origin, counter-clockwise, in radians.</summary>
    public double AngleRadians { get; }

    /// <summary>Translation applied after the rotation, in millimetres.</summary>
    public Vector2 TranslationMm { get; }

    /// <summary>Whether the placement moves nothing (within 1e-9 rad and 1e-6 mm).</summary>
    public bool IsIdentity =>
        Math.Abs(Math.IEEERemainder(AngleRadians, 2 * Math.PI)) < 1e-9 && TranslationMm.Modulus() < 1e-6;

    /// <summary>Places a point.</summary>
    /// <param name="point">Point in drawing millimetres.</param>
    public Vector2 Apply(Vector2 point) => Rotate(point) + TranslationMm;

    /// <summary>Turns a direction (no translation).</summary>
    /// <param name="direction">Direction in the drawing.</param>
    public Vector2 Rotate(Vector2 direction)
    {
        double c = Math.Cos(AngleRadians), s = Math.Sin(AngleRadians);
        return new Vector2(c * direction.X - s * direction.Y, s * direction.X + c * direction.Y);
    }

    /// <summary>The placement that takes placed points back to the drawing.</summary>
    public PlanTransform Inverse()
    {
        var back = new PlanTransform(-AngleRadians, Vector2.Zero);
        return new PlanTransform(-AngleRadians, -back.Rotate(TranslationMm));
    }

    /// <summary>The rotation as a netDxf matrix about Z, for <c>EntityObject.TransformBy</c>.</summary>
    public Matrix3 RotationMatrix() => Matrix3.RotationZ(AngleRadians);

    /// <summary>The translation as a netDxf vector, for <c>EntityObject.TransformBy</c>.</summary>
    public Vector3 Translation3() => new(TranslationMm.X, TranslationMm.Y, 0);

    /// <inheritdoc />
    public override string ToString() =>
        $"rotate {AngleRadians * 180 / Math.PI:0.###}°, move ({TranslationMm.X:0.#}, {TranslationMm.Y:0.#}) mm";
}
