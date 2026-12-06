using Plan2BIM.Core.Drawings;

namespace Plan2BIM.Core.Pipeline;

/// <summary>
/// The unit a drawing is read in, where it came from, and what the file declares and the walls
/// measure, for the import summary.
/// </summary>
/// <param name="Unit">The unit the drawing is read in; never <see cref="DrawingUnit.Unknown"/>.</param>
/// <param name="Source">Where <paramref name="Unit"/> came from.</param>
/// <param name="FileUnit">The unit the file declares; <see cref="DrawingUnit.Unknown"/> when it gives none.</param>
/// <param name="MeasuredUnit">The unit the wall thicknesses match; <see cref="DrawingUnit.Unknown"/> when they tell none.</param>
public sealed record class DrawingUnitResolution(
    DrawingUnit Unit, DrawingUnitSource Source, DrawingUnit FileUnit, DrawingUnit MeasuredUnit)
{
    /// <summary>Millimetres, assumed: nothing chosen, declared or measured.</summary>
    public static DrawingUnitResolution AssumedMillimetres { get; } =
        new(DrawingUnit.Millimetres, DrawingUnitSource.Assumed, DrawingUnit.Unknown, DrawingUnit.Unknown);

    /// <summary>Millimetres per drawing unit: the factor the drawing was scaled by.</summary>
    public double Factor => DrawingUnits.Millimetres(Unit);

    /// <summary>Whether the file declares a unit other than the one the drawing is read in.</summary>
    public bool FileDisagrees => FileUnit != DrawingUnit.Unknown && FileUnit != Unit;

    /// <summary>Whether the walls measure a unit other than the one the user chose.</summary>
    public bool MeasurementDisagrees => MeasuredUnit != DrawingUnit.Unknown && MeasuredUnit != Unit;

    /// <summary>One line for the import summary (<c>Units: centimetres (from the wall thicknesses; the file says millimetres), scaled ×10</c>).</summary>
    public string Describe()
    {
        string source = Source switch
        {
            DrawingUnitSource.Chosen => "chosen",
            DrawingUnitSource.Measured => "from the wall thicknesses",
            DrawingUnitSource.File => "declared by the file",
            _ => "assumed: the file declares none and no wall could be measured"
        };

        var notes = new List<string> { source };
        if (Source != DrawingUnitSource.File && FileDisagrees)
            notes.Add($"the file says {DrawingUnits.Name(FileUnit)}");
        if (Source == DrawingUnitSource.Chosen && MeasurementDisagrees)
            notes.Add($"the walls match {DrawingUnits.Name(MeasuredUnit)}");

        string scale = Factor == 1.0 ? string.Empty : $", scaled ×{Factor.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)} to millimetres";
        return $"Units: {DrawingUnits.Name(Unit)} ({string.Join("; ", notes)}){scale}";
    }

    /// <summary>
    /// A warning for the summary when the sources of the unit disagree; <c>null</c> when they agree.
    /// </summary>
    public string? Warning =>
        Source == DrawingUnitSource.Chosen && MeasurementDisagrees
            ? $"The chosen unit is {DrawingUnits.Name(Unit)}, but the wall thicknesses match {DrawingUnits.Name(MeasuredUnit)}. Check the sizes of the imported elements."
            : Source == DrawingUnitSource.Measured && FileDisagrees
                ? $"The file declares {DrawingUnits.Name(FileUnit)} (INSUNITS), but the wall thicknesses match {DrawingUnits.Name(Unit)}; the drawing is read in {DrawingUnits.Name(Unit)}."
                : null;
}
