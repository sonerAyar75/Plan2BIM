using Autodesk.Revit.DB;
using Control = System.Windows.Forms.Control;
using DxfToRevit.Core.Floors;
using DxfToRevit.Core.Import;
using System.Windows.Forms;

namespace DxfToRevit.Addin.Settings;

/// <summary>
/// The floor settings of <see cref="FloorImportModule"/>: the storey build-up (level to slab top)
/// and the thinnest screed, the floor type slabs are made from, and the finish types: one row per
/// finish code of the DXF and a default row (<c>*</c>), each with the floor type its finish type is
/// made from. Disabled when neither slabs nor finishes are imported.
/// </summary>
internal sealed class FloorSettingsSection : IImportSettingsSection
{
    /// <summary>List entry for "no type chosen": the default floor type of the project.</summary>
    private const string DefaultTypeText = "(default floor type)";

    private readonly FloorImportSettings _settings;
    private readonly IReadOnlyList<string> _finishCodes;
    private readonly NumericUpDown _buildUp = Number(0, 50);
    private readonly NumericUpDown _minScreed = Number(0, 20);
    private readonly ComboBox _slabType = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
    private readonly DataGridView _finishTypes = new()
    {
        Width = 520,
        Height = 130,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        RowHeadersVisible = false,
        SelectionMode = DataGridViewSelectionMode.CellSelect,
        EditMode = DataGridViewEditMode.EditOnEnter
    };

    private GroupBox? _group;

    /// <summary>Creates the section.</summary>
    /// <param name="settings">Session floor settings, read for the initial state and written by <see cref="Save"/>.</param>
    /// <param name="finishCodes">Finish codes of the DXF; empty without a DXF.</param>
    public FloorSettingsSection(FloorImportSettings settings, IReadOnlyList<string> finishCodes)
    {
        _settings = settings;
        _finishCodes = finishCodes;
        _buildUp.Value = Clamp(_buildUp, settings.BuildUpDepthCm);
        _minScreed.Value = Clamp(_minScreed, settings.MinScreedCm);
    }

    /// <inheritdoc />
    public IReadOnlyList<Control> CreateControls(ImportSettingsContext context)
    {
        IReadOnlyList<string> types = FloorTypeNames(context.Document);

        _slabType.Items.Add(DefaultTypeText);
        foreach (string type in types)
            _slabType.Items.Add(type);
        int slabIndex = _settings.SlabTypeKey is null ? -1 : _slabType.Items.IndexOf(_settings.SlabTypeKey);
        _slabType.SelectedIndex = slabIndex >= 0 ? slabIndex : 0;

        var codeColumn = new DataGridViewTextBoxColumn { HeaderText = "Finish code", ReadOnly = true, Width = 170 };
        var typeColumn = new DataGridViewComboBoxColumn
        {
            HeaderText = "Made from floor type",
            Width = 330,
            FlatStyle = FlatStyle.Flat,
            DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton
        };
        typeColumn.Items.Add(DefaultTypeText);
        foreach (string type in types)
            typeColumn.Items.Add(type);
        _finishTypes.Columns.Add(codeColumn);
        _finishTypes.Columns.Add(typeColumn);

        foreach (string code in _finishCodes.Append(FloorFinishTypeMap.DefaultCode))
        {
            string? key = _settings.FinishTypeMap.Entries
                .LastOrDefault(e => string.Equals(e.Code, code, StringComparison.OrdinalIgnoreCase))?.TypeKey;
            string shown = key is not null && types.Contains(key, StringComparer.OrdinalIgnoreCase)
                ? types.First(t => string.Equals(t, key, StringComparison.OrdinalIgnoreCase))
                : DefaultTypeText;
            _finishTypes.Rows.Add(code, shown);
        }

        _group = new GroupBox
        {
            Text = "Floors",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10),
            Dock = DockStyle.Top
        };
        var layout = new TableLayoutPanel { ColumnCount = 2, RowCount = 6, AutoSize = true, Dock = DockStyle.Fill };
        layout.Controls.Add(Text("Storey build-up, level to slab top (cm):"), 0, 0);
        layout.Controls.Add(_buildUp, 1, 0);
        layout.Controls.Add(Text("Thinnest screed without a warning (cm):"), 0, 1);
        layout.Controls.Add(_minScreed, 1, 1);
        layout.Controls.Add(Text("Slab types are made from:"), 0, 2);
        layout.Controls.Add(_slabType, 1, 2);
        var finishLabel = Text(
            "Finish types (finish and screed as one floor) are made from these floor types.\n" +
            "The row * is used for codes without their own row.");
        layout.Controls.Add(finishLabel, 0, 3);
        layout.SetColumnSpan(finishLabel, 2);
        layout.Controls.Add(_finishTypes, 0, 4);
        layout.SetColumnSpan(_finishTypes, 2);
        _group.Controls.Add(layout);

        Refresh(context);
        return new Control[] { _group };
    }

    /// <inheritdoc />
    public void Refresh(ImportSettingsContext context)
    {
        if (_group is not null)
            _group.Enabled = context.IsIncluded(ImportCategories.Slabs) || context.IsIncluded(ImportCategories.FloorFinishes);
    }

    /// <inheritdoc />
    public bool Confirm(IWin32Window owner, ImportSettingsContext context) => true;

    /// <inheritdoc />
    public void Save()
    {
        _finishTypes.EndEdit();
        _settings.BuildUpDepthCm = (double)_buildUp.Value;
        _settings.MinScreedCm = (double)_minScreed.Value;
        _settings.SlabTypeKey = _slabType.SelectedItem is string slab && slab != DefaultTypeText ? slab : null;

        var rows = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (DataGridViewRow row in _finishTypes.Rows)
        {
            if (row.Cells[0].Value is not string code)
                continue;
            rows[code] = row.Cells[1].Value is string type && type != DefaultTypeText ? type : null;
        }

        if (rows.Count > 0)
            _settings.FinishTypeMap = _settings.FinishTypeMap.With(rows);
    }

    /// <summary>The names of the floor types of the project (not foundation slabs), sorted.</summary>
    private static IReadOnlyList<string> FloorTypeNames(Document document) =>
        new FilteredElementCollector(document)
            .OfClass(typeof(FloorType))
            .Cast<FloorType>()
            .Where(t => !t.IsFoundationSlab)
            .Select(t => t.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

    private static NumericUpDown Number(int min, int max) => new()
    {
        Minimum = min,
        Maximum = max,
        DecimalPlaces = 1,
        Increment = 0.5m,
        Width = 70
    };

    private static decimal Clamp(NumericUpDown box, double value) =>
        Math.Min(box.Maximum, Math.Max(box.Minimum, (decimal)value));

    private static Label Text(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(3, 6, 3, 3) };
}
