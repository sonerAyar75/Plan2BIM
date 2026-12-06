using System.Globalization;

namespace Plan2BIM.Revit.Links;

/// <summary>
/// Checks a link's import units and scale factors against the millimetres the readers measure in.
/// No Revit API calls, so it is unit-tested.
/// </summary>
/// <remarks>
/// Plan2BIM reads the linked file itself, always in millimetres. Revit draws the link in its import
/// units times its scale factors; when they are not millimetres and 1, the link on screen and the
/// imported elements would not have the same size, so the link is refused. A value Revit does not
/// give is not checked.
/// </remarks>
public static class LinkedDrawingUnits
{
    /// <summary>Largest accepted deviation of a scale factor from 1.</summary>
    public const double Tolerance = 1e-9;

    /// <summary>Why the link's units cannot be imported; <c>null</c> when they can.</summary>
    /// <param name="importUnits">The link type's "Import Units" as Revit shows it (for example "Millimeter"); <c>null</c> when unknown.</param>
    /// <param name="typeScale">The link type's "Scale Factor"; <c>null</c> when unknown.</param>
    /// <param name="instanceScale">The link instance's scale; <c>null</c> when unknown.</param>
    public static string? Problem(string? importUnits, double? typeScale, double? instanceScale)
    {
        if (!string.IsNullOrWhiteSpace(importUnits) && !importUnits.Contains("millimet", StringComparison.OrdinalIgnoreCase))
            return $"The link's Import Units are {importUnits}. Plan2BIM reads drawings in millimetres: set Import Units to Millimeter in the link's type properties.";

        if (typeScale is double t && Math.Abs(t - 1) > Tolerance)
            return $"The link's Scale Factor is {Format(t)}. Set it to 1 in the link's type properties.";

        if (instanceScale is double i && Math.Abs(i - 1) > Tolerance)
            return $"The link instance is scaled ({Format(i)}). Set its scale to 1.";

        return null;
    }

    /// <summary>One line describing the units, for the import summary.</summary>
    /// <param name="importUnits">Import units; <c>null</c> when unknown.</param>
    /// <param name="typeScale">Type scale factor; <c>null</c> when unknown.</param>
    /// <param name="instanceScale">Instance scale; <c>null</c> when unknown.</param>
    public static string Describe(string? importUnits, double? typeScale, double? instanceScale) =>
        $"Import units: {importUnits ?? "-"}, scale factor: {Format(typeScale)}, instance scale: {Format(instanceScale)}.";

    private static string Format(double? value) => value is double v ? v.ToString("0.######", CultureInfo.InvariantCulture) : "-";
}
