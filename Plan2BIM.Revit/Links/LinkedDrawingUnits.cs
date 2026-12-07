using System.Globalization;
using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Pipeline;

namespace Plan2BIM.Revit.Links;

/// <summary>
/// Checks a link's import units and scale factors against the unit Plan2BIM reads the drawing in.
/// No Revit API calls, so it is unit-tested.
/// </summary>
/// <remarks>
/// Plan2BIM reads the linked file itself and decides its unit (<see cref="DrawingUnitResolver"/>).
/// Revit draws the link in its import units times its scale factors. When the import units are
/// another unit, or a scale factor is not 1, the link on screen and the imported elements would not
/// have the same size, so the import stops. A value Revit does not give is not checked.
/// </remarks>
public static class LinkedDrawingUnits
{
    /// <summary>Largest accepted deviation of a scale factor from 1.</summary>
    public const double Tolerance = 1e-9;

    /// <summary>Why the link's scale factors cannot be imported; <c>null</c> when they can.</summary>
    /// <param name="typeScale">The link type's "Scale Factor"; <c>null</c> when unknown.</param>
    /// <param name="instanceScale">The link instance's scale; <c>null</c> when unknown.</param>
    public static string? Problem(double? typeScale, double? instanceScale)
    {
        if (typeScale is double t && Math.Abs(t - 1) > Tolerance)
            return $"The link's Scale Factor is {Format(t)}. Set it to 1 in the link's type properties.";

        if (instanceScale is double i && Math.Abs(i - 1) > Tolerance)
            return $"The link instance is scaled ({Format(i)}). Set its scale to 1.";

        return null;
    }

    /// <summary>
    /// Why the link's import units do not fit the unit the drawing is read in; <c>null</c> when they
    /// fit or Revit gives no import units.
    /// </summary>
    /// <param name="importUnits">The link type's "Import Units" as Revit shows it (for example "Centimeter"); <c>null</c> when unknown.</param>
    /// <param name="units">The unit the drawing is read in.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="units"/> is <c>null</c>.</exception>
    public static string? Mismatch(string? importUnits, DrawingUnitResolution units)
    {
        ArgumentNullException.ThrowIfNull(units);
        DrawingUnit link = DrawingUnits.Parse(importUnits);
        if (link == DrawingUnit.Unknown || link == units.Unit)
            return null;

        double ratio = DrawingUnits.Millimetres(link) / DrawingUnits.Millimetres(units.Unit);
        string size = ratio > 1 ? $"{Format(ratio)} times larger" : $"{Format(1 / ratio)} times smaller";
        string why = units.Source == DrawingUnitSource.Chosen ? "chosen" : units.Source == DrawingUnitSource.Measured ? "from the wall thicknesses" : "declared by the file";
        return $"The drawing is read in {DrawingUnits.Name(units.Unit)} ({why}), but the link's Import Units are {importUnits}: " +
               $"Revit shows the link {size} than the elements would be. Set Import Units to {RevitName(units.Unit)} in the link's type properties, " +
               "or choose the drawing units on the General page of the settings.";
    }

    /// <summary>One line describing the units, for the import summary.</summary>
    /// <param name="importUnits">Import units; <c>null</c> when unknown.</param>
    /// <param name="typeScale">Type scale factor; <c>null</c> when unknown.</param>
    /// <param name="instanceScale">Instance scale; <c>null</c> when unknown.</param>
    public static string Describe(string? importUnits, double? typeScale, double? instanceScale) =>
        $"Import units: {importUnits ?? "-"}, scale factor: {Format(typeScale)}, instance scale: {Format(instanceScale)}.";

    /// <summary>The unit as Revit's Import Units list names it.</summary>
    private static string RevitName(DrawingUnit unit) => unit switch
    {
        DrawingUnit.Millimetres => "Millimeter",
        DrawingUnit.Centimetres => "Centimeter",
        DrawingUnit.Decimetres => "Decimeter",
        DrawingUnit.Metres => "Meter",
        DrawingUnit.Inches => "Inch",
        DrawingUnit.Feet => "Foot",
        _ => unit.ToString()
    };

    private static string Format(double? value) => value is double v ? v.ToString("0.######", CultureInfo.InvariantCulture) : "-";
}
