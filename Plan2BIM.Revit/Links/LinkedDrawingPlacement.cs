using Plan2BIM.Core.Geometry;
using Plan2BIM.Revit.Common;
using netDxf;

namespace Plan2BIM.Revit.Links;

/// <summary>
/// Turns the transform of a linked CAD instance (origin and basis in feet, as Revit gives them)
/// into the placement of the drawing in the plan, or says why it cannot be used. No Revit API
/// calls, so it is unit-tested.
/// </summary>
/// <remarks>
/// Only a turn about the vertical axis and a move are accepted. A mirrored, tilted or scaled link
/// would change what the readers measure in the drawing (wall thicknesses, sizes), so it is
/// refused instead of being imported wrongly. The height of the link is not used: the level
/// chosen in the settings gives the height.
/// </remarks>
public static class LinkedDrawingPlacement
{
    /// <summary>Largest accepted deviation of a basis vector from unit length or from the plan.</summary>
    public const double Tolerance = 1e-6;

    /// <summary>Reads the placement from a link transform.</summary>
    /// <param name="originFeet">Origin of the transform, in feet.</param>
    /// <param name="basisX">X basis vector.</param>
    /// <param name="basisY">Y basis vector.</param>
    /// <param name="basisZ">Z basis vector.</param>
    /// <param name="placement">Placement in millimetres; <c>null</c> when refused.</param>
    /// <param name="problem">Why the link cannot be used; <c>null</c> when accepted.</param>
    /// <returns>Whether the link can be placed.</returns>
    public static bool TryCreate(
        (double X, double Y, double Z) originFeet,
        (double X, double Y, double Z) basisX,
        (double X, double Y, double Z) basisY,
        (double X, double Y, double Z) basisZ,
        out PlanTransform? placement,
        out string? problem)
    {
        placement = null;
        problem = null;

        double scaleX = Length(basisX), scaleY = Length(basisY), scaleZ = Length(basisZ);
        if (Math.Abs(scaleX - 1) > Tolerance || Math.Abs(scaleY - 1) > Tolerance || Math.Abs(scaleZ - 1) > Tolerance)
        {
            problem = $"The link is scaled ({scaleX:0.######}). Plan2BIM reads drawings at their own size in millimetres.";
            return false;
        }

        if (Math.Abs(basisX.Z) > Tolerance || Math.Abs(basisY.Z) > Tolerance || Math.Abs(Math.Abs(basisZ.Z) - 1) > Tolerance)
        {
            problem = "The link is tilted out of the plan.";
            return false;
        }

        double handedness = (basisX.X * basisY.Y - basisX.Y * basisY.X) * basisZ.Z;
        if (handedness < 0)
        {
            problem = "The link is mirrored. Mirror the drawing in AutoCAD instead.";
            return false;
        }

        double angle = Math.Atan2(basisX.Y, basisX.X);
        placement = new PlanTransform(angle, new Vector2(
            LengthUnitConverter.FeetToMm(originFeet.X),
            LengthUnitConverter.FeetToMm(originFeet.Y)));
        return true;
    }

    private static double Length((double X, double Y, double Z) v) => Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
}
