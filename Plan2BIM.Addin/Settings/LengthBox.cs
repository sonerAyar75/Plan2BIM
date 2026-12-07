using System.ComponentModel;
using System.Globalization;
using System.Windows.Forms;
using Autodesk.Revit.DB;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// A length input in the length units of the Revit project, metric or imperial: it shows the value
/// as the project formats lengths (<c>3000</c>, <c>300 cm</c>, <c>9' 10"</c>) and reads what Revit
/// reads in a length field (<c>3m</c>, <c>9' 10"</c>, <c>118"</c>). The value is kept in millimetres,
/// within a range; text that is not a length is put back to the last value when the box is left.
/// </summary>
/// <remarks>
/// Without project units (before <see cref="UseUnits"/>) the box shows and reads plain millimetres.
/// </remarks>
internal sealed class LengthBox : TextBox
{
    private readonly double _minMm;
    private readonly double _maxMm;
    private Units? _units;
    private double _mm;
    private string _shown = string.Empty;

    /// <summary>Creates the box.</summary>
    /// <param name="minMm">Smallest value, in millimetres.</param>
    /// <param name="maxMm">Largest value, in millimetres.</param>
    /// <param name="valueMm">Value shown first, in millimetres.</param>
    public LengthBox(double minMm, double maxMm, double valueMm)
    {
        _minMm = minMm;
        _maxMm = maxMm;
        _mm = Clamp(valueMm);
        Width = 110;
        ShowValue();
    }

    /// <summary>
    /// The value in millimetres. Reading it reads the text as it stands (also when the box has not
    /// been left yet); setting it shows it in the project units.
    /// </summary>
    public double ValueMm
    {
        // Text not edited keeps the exact value: the project format may round it (5 mm in metres).
        get => Text == _shown ? _mm : TryParse(_units, Text, out double mm) ? Clamp(mm) : _mm;
        set
        {
            _mm = Clamp(value);
            ShowValue();
        }
    }

    /// <summary>Shows and reads lengths in the units of a project from now on.</summary>
    /// <param name="units">The project units (<c>Document.GetUnits()</c>).</param>
    public void UseUnits(Units units)
    {
        _mm = ValueMm;
        _units = units;
        ShowValue();
    }

    /// <summary>A length in millimetres as the project shows lengths; plain millimetres without units.</summary>
    /// <param name="units">Project units; <c>null</c> for millimetres.</param>
    /// <param name="mm">Length in millimetres.</param>
    public static string Format(Units? units, double mm) =>
        units is null
            ? mm.ToString("0.#", CultureInfo.CurrentCulture)
            : UnitFormatUtils.Format(units, SpecTypeId.Length, UnitUtils.ConvertToInternalUnits(mm, UnitTypeId.Millimeters), true);

    /// <summary>Reads a length typed as in a Revit length field.</summary>
    /// <param name="units">Project units; <c>null</c> for plain millimetres.</param>
    /// <param name="text">Text typed.</param>
    /// <param name="mm">The length in millimetres.</param>
    /// <returns>Whether the text is a length.</returns>
    public static bool TryParse(Units? units, string text, out double mm)
    {
        mm = 0;
        if (units is null)
            return double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out mm);
        if (!UnitFormatUtils.TryParse(units, SpecTypeId.Length, text, out double feet))
            return false;
        mm = UnitUtils.ConvertFromInternalUnits(feet, UnitTypeId.Millimeters);
        return true;
    }

    /// <inheritdoc />
    /// <remarks>The text is read when the box is left: a length is kept within the range, anything else is put back.</remarks>
    protected override void OnValidating(CancelEventArgs e)
    {
        _mm = ValueMm;
        ShowValue();
        base.OnValidating(e);
    }

    private double Clamp(double mm) => Math.Min(_maxMm, Math.Max(_minMm, mm));

    private void ShowValue() => Text = _shown = Format(_units, _mm);
}
