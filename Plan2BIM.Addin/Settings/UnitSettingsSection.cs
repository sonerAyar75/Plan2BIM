using System.Drawing;
using System.Windows.Forms;
using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Revit.Links;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// The "Drawing units" group of the General page: automatic (the unit the wall thicknesses match,
/// else the one the file declares) or a chosen unit, with what was found in the drawing.
/// </summary>
internal sealed class UnitSettingsSection : IImportSettingsSection, IChecklistItem
{
    private static readonly DrawingUnit[] Choices =
    {
        DrawingUnit.Millimetres, DrawingUnit.Centimetres, DrawingUnit.Metres,
        DrawingUnit.Decimetres, DrawingUnit.Inches, DrawingUnit.Feet
    };

    private readonly DrawingUnitSettings _settings;
    private readonly DrawingUnitResolution? _found;
    private readonly string? _linkImportUnits;
    private readonly ComboBox _units = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };

    /// <summary>Creates the section.</summary>
    /// <param name="settings">Session unit settings, read for the initial state and written by <see cref="Save"/>.</param>
    /// <param name="found">What the analysis found in the drawing; <c>null</c> without a drawing.</param>
    /// <param name="linkImportUnits">Import Units of the link being imported; <c>null</c> for a file or when unknown.</param>
    public UnitSettingsSection(DrawingUnitSettings settings, DrawingUnitResolution? found, string? linkImportUnits = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _found = found;
        _linkImportUnits = linkImportUnits;
    }

    /// <inheritdoc />
    public ImportSettingsPage Page => ImportSettingsPage.General;

    /// <inheritdoc />
    public IReadOnlyList<Control> CreateControls(ImportSettingsContext context)
    {
        DrawingUnit automatic = _found is null ? DrawingUnit.Unknown : Automatic(_found);
        _units.Items.Add(new UnitItem(null, automatic == DrawingUnit.Unknown ? "Automatic" : $"Automatic ({DrawingUnits.Name(automatic)})"));
        foreach (DrawingUnit unit in Choices)
            _units.Items.Add(new UnitItem(unit, Capitalised(DrawingUnits.Name(unit))));
        _units.SelectedIndex = _settings.Unit is DrawingUnit chosen ? Array.IndexOf(Choices, chosen) + 1 : 0;

        var group = new GroupBox { Text = "Drawing Units", AutoSize = true, Dock = DockStyle.Top, Padding = new Padding(10) };
        var layout = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, Dock = DockStyle.Fill };
        var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        row.Controls.Add(new Label { Text = "Units:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 10, 3) });
        row.Controls.Add(_units);
        layout.Controls.Add(row);

        foreach ((string text, bool warning) in Notes(_found, _linkImportUnits))
            layout.Controls.Add(new Label { Text = text, AutoSize = true, MaximumSize = new Size(560, 0), ForeColor = warning ? Color.DarkRed : SystemColors.GrayText, Margin = new Padding(3, 3, 3, 0) });

        group.Controls.Add(layout);
        return new Control[] { group };
    }

    /// <inheritdoc />
    public void Refresh(ImportSettingsContext context)
    {
    }

    /// <inheritdoc />
    public bool Confirm(IWin32Window owner, ImportSettingsContext context) => true;

    /// <inheritdoc />
    public void Save() => _settings.Unit = (_units.SelectedItem as UnitItem)?.Unit;

    /// <inheritdoc />
    public string ChecklistTitle => "Units";

    /// <inheritdoc />
    public int ChecklistOrder => 10;

    /// <inheritdoc />
    /// <remarks>
    /// With the unit chosen in the list: a link whose Import Units differ blocks the import (the
    /// link and the elements would differ in size); a chosen unit the walls disagree with, or a unit
    /// assumed for want of any other, is a warning.
    /// </remarks>
    public ChecklistStatus Check(ImportSettingsContext context)
    {
        if (Current() is not DrawingUnitResolution current)
            return ChecklistStatus.Ready("Automatic");

        if (LinkedDrawingUnits.Mismatch(_linkImportUnits, current) is string mismatch)
            return ChecklistStatus.Blocking(mismatch);

        string text = Capitalised(current.Describe().Replace("Units: ", string.Empty));
        if (current.Source == DrawingUnitSource.Chosen && current.MeasurementDisagrees)
            return ChecklistStatus.Warning($"{text}. Check the sizes of the elements.", "the chosen units differ from the walls");
        if (current.Source == DrawingUnitSource.Assumed)
            return ChecklistStatus.Warning($"{text}. Choose the units if the drawing is not in millimetres.", "the units are assumed");
        return ChecklistStatus.Ready(text);
    }

    /// <summary>The units the drawing would be read in with the choice of the list; <c>null</c> without a drawing.</summary>
    private DrawingUnitResolution? Current()
    {
        if (_found is null)
            return null;
        if ((_units.SelectedItem as UnitItem)?.Unit is DrawingUnit chosen)
            return _found with { Unit = chosen, Source = DrawingUnitSource.Chosen };

        DrawingUnitSource source = _found.MeasuredUnit != DrawingUnit.Unknown ? DrawingUnitSource.Measured
            : _found.FileUnit != DrawingUnit.Unknown ? DrawingUnitSource.File
            : DrawingUnitSource.Assumed;
        return _found with { Unit = Automatic(_found), Source = source };
    }

    /// <summary>The unit "Automatic" stands for: what the walls measure, else what the file declares.</summary>
    private static DrawingUnit Automatic(DrawingUnitResolution found) =>
        found.MeasuredUnit != DrawingUnit.Unknown ? found.MeasuredUnit
        : found.FileUnit != DrawingUnit.Unknown ? found.FileUnit
        : DrawingUnit.Millimetres;

    /// <summary>What the drawing tells about its unit, as lines for the group.</summary>
    private static IEnumerable<(string Text, bool Warning)> Notes(DrawingUnitResolution? found, string? linkImportUnits)
    {
        if (found is null)
            yield break;

        yield return (found.MeasuredUnit == DrawingUnit.Unknown
            ? "The unit cannot be determined from the wall thicknesses (no wall with two faces measured)."
            : $"The wall thicknesses match {DrawingUnits.Name(found.MeasuredUnit)}.", false);
        yield return ($"The file declares {DrawingUnits.Name(found.FileUnit)} (INSUNITS).", false);
        if (found.MeasuredUnit != DrawingUnit.Unknown && found.FileUnit != DrawingUnit.Unknown && found.MeasuredUnit != found.FileUnit)
            yield return ($"They disagree: Automatic reads the drawing in {DrawingUnits.Name(found.MeasuredUnit)}.", true);
        if (found.Source == DrawingUnitSource.Chosen && found.Warning is string warning)
            yield return (warning, true);
        if (LinkedDrawingUnits.Mismatch(linkImportUnits, found) is string mismatch)
            yield return (mismatch, true);
    }

    private static string Capitalised(string text) => text.Length == 0 ? text : char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>An item of the unit list.</summary>
    private sealed record class UnitItem(DrawingUnit? Unit, string Text)
    {
        public override string ToString() => Text;
    }
}
