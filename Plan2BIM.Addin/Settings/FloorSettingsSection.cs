using Autodesk.Revit.DB;
using Control = System.Windows.Forms.Control;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// The floor settings of <see cref="FloorImportModule"/>: the storey build-up (slab top, the level, to the finished floor)
/// and the thinnest screed, the floor type slabs are made from, and the finish types: one row per
/// finish code of the drawing and a default row (<c>*</c>), each with the floor type its finish type is
/// made from; and the room finishes and thresholds. The groups are disabled when their floors are
/// not imported.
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
        Width = 480,
        Height = 180,
        BackgroundColor = System.Drawing.SystemColors.Window,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        RowHeadersVisible = false,
        SelectionMode = DataGridViewSelectionMode.CellSelect,
        EditMode = DataGridViewEditMode.EditOnEnter
    };

    /// <summary>List entry for "the finish of the room the door opens into".</summary>
    private const string SwingRoomText = "(room the door opens into)";

    private readonly CheckBox _useRooms = new()
    {
        Text = "Lay the finish of a text on a finish layer over its whole room",
        AutoSize = true
    };

    private readonly Label _roomsNote = new()
    {
        AutoSize = true,
        ForeColor = System.Drawing.Color.Firebrick,
        Margin = new Padding(20, 0, 3, 6)
    };

    private readonly CheckBox _thresholds = new() { Text = "Thresholds under doors and passages", AutoSize = true };
    private readonly ComboBox _thresholdCode = new() { DropDownStyle = ComboBoxStyle.DropDown, Width = 230 };
    private readonly NumericUpDown _thresholdThickness = Number(0, 20);

    private GroupBox? _heightsGroup;
    private GroupBox? _finishGroup;
    private GroupBox? _roomsGroup;
    private bool _modelHasWalls;

    /// <summary>Creates the section.</summary>
    /// <param name="settings">Session floor settings, read for the initial state and written by <see cref="Save"/>.</param>
    /// <param name="finishCodes">Finish codes of the drawing; empty without a drawing.</param>
    public FloorSettingsSection(FloorImportSettings settings, IReadOnlyList<string> finishCodes)
    {
        _settings = settings;
        _finishCodes = finishCodes;
        _buildUp.Value = Clamp(_buildUp, settings.BuildUpDepthCm);
        _minScreed.Value = Clamp(_minScreed, settings.MinScreedCm);
        _useRooms.Checked = settings.UseRoomLabels;
        _thresholds.Checked = settings.CreateThresholds;
        _thresholdThickness.Minimum = 0.5m;
        _thresholdThickness.Value = Clamp(_thresholdThickness, settings.ThresholdThicknessCm);
    }

    /// <inheritdoc />
    public ImportSettingsPage Page => ImportSettingsPage.Floors;

    /// <inheritdoc />
    public IReadOnlyList<Control> CreateControls(ImportSettingsContext context)
    {
        IReadOnlyList<string> types = FloorTypeNames(context.Document);

        _slabType.Items.Add(DefaultTypeText);
        foreach (string type in types)
            _slabType.Items.Add(type);
        int slabIndex = _settings.SlabTypeKey is null ? -1 : _slabType.Items.IndexOf(_settings.SlabTypeKey);
        _slabType.SelectedIndex = slabIndex >= 0 ? slabIndex : 0;

        var codeColumn = new DataGridViewTextBoxColumn { HeaderText = "Finish code", ReadOnly = true, FillWeight = 40 };
        var typeColumn = new DataGridViewComboBoxColumn
        {
            HeaderText = "Made from floor type",
            FillWeight = 60,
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

        _heightsGroup = Group("Heights and slab type");
        var heights = new TableLayoutPanel { ColumnCount = 2, RowCount = 4, AutoSize = true, Dock = DockStyle.Fill };
        heights.Controls.Add(Text("Finished floor above the slab top (cm):"), 0, 0);
        heights.Controls.Add(_buildUp, 1, 0);
        heights.Controls.Add(Text("Thinnest screed without a warning (cm):"), 0, 1);
        heights.Controls.Add(_minScreed, 1, 1);
        heights.Controls.Add(Text("Slab types are made from:"), 0, 2);
        heights.Controls.Add(_slabType, 0, 3);
        heights.SetColumnSpan(_slabType, 2);
        _heightsGroup.Controls.Add(heights);

        _finishGroup = Group("Finish types");
        var finishes = new TableLayoutPanel { ColumnCount = 1, RowCount = 2, AutoSize = true, Dock = DockStyle.Fill };
        finishes.Controls.Add(Text(
            "Finish and screed become one floor; its type is made from the floor type of its code.\n" +
            "The row * is used for codes without their own row."), 0, 0);
        finishes.Controls.Add(_finishTypes, 0, 1);
        _finishGroup.Controls.Add(finishes);

        _modelHasWalls = new FilteredElementCollector(context.Document).OfClass(typeof(Wall)).GetElementCount() > 0;
        _thresholdCode.Items.Add(SwingRoomText);
        foreach (string code in _finishCodes)
            _thresholdCode.Items.Add(code);
        if (string.IsNullOrWhiteSpace(_settings.ThresholdCode))
            _thresholdCode.SelectedIndex = 0;
        else
            _thresholdCode.Text = _settings.ThresholdCode;
        _thresholdCode.TextChanged += (_, _) => UpdateThresholdState();
        _thresholds.CheckedChanged += (_, _) => UpdateThresholdState();

        _roomsGroup = Group("Rooms and thresholds");
        var rooms = new TableLayoutPanel { ColumnCount = 1, RowCount = 4, AutoSize = true, Dock = DockStyle.Fill };
        rooms.Controls.Add(_useRooms, 0, 0);
        rooms.Controls.Add(_roomsNote, 0, 1);
        rooms.Controls.Add(_thresholds, 0, 2);
        var threshold = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, AutoSize = true, Margin = new Padding(20, 0, 3, 3) };
        threshold.Controls.Add(Text("Threshold finish:"), 0, 0);
        threshold.Controls.Add(_thresholdCode, 1, 0);
        threshold.Controls.Add(Text("Its thickness (cm):"), 0, 1);
        threshold.Controls.Add(_thresholdThickness, 1, 1);
        rooms.Controls.Add(threshold, 0, 3);
        _roomsGroup.Controls.Add(rooms);

        Refresh(context);
        return new Control[] { _heightsGroup, _finishGroup, _roomsGroup };
    }

    /// <inheritdoc />
    /// <remarks>
    /// Room finishes need the walls that bound the rooms: without walls in the model and without
    /// walls in this import, the option is locked and says so.
    /// </remarks>
    public void Refresh(ImportSettingsContext context)
    {
        bool slabs = context.IsIncluded(ImportCategories.Slabs);
        bool finishes = context.IsIncluded(ImportCategories.FloorFinishes);
        if (_heightsGroup is not null)
            _heightsGroup.Enabled = slabs || finishes;
        _slabType.Enabled = slabs;
        if (_finishGroup is not null)
            _finishGroup.Enabled = finishes;
        if (_roomsGroup is not null)
            _roomsGroup.Enabled = finishes;

        bool walls = _modelHasWalls || context.IsIncluded(ImportCategories.Walls);
        _useRooms.Enabled = walls;
        _roomsNote.Text = walls
            ? string.Empty
            : "Create the walls first: the rooms are bounded by them (import walls now, or before).";
        _roomsNote.Visible = !walls;

        _thresholds.Enabled = context.IsIncluded(ImportCategories.Doors) || context.IsIncluded(ImportCategories.EmptyOpenings);
        UpdateThresholdState();
    }

    /// <summary>The threshold finish is chosen only with thresholds; its thickness only for a fixed finish.</summary>
    private void UpdateThresholdState()
    {
        bool on = _thresholds.Enabled && _thresholds.Checked;
        _thresholdCode.Enabled = on;
        _thresholdThickness.Enabled = on && FixedThresholdCode() is not null;
    }

    /// <summary>The fixed threshold code typed or chosen; <c>null</c> for the room the door opens into.</summary>
    private string? FixedThresholdCode()
    {
        string text = _thresholdCode.Text.Trim();
        return text.Length == 0 || text == SwingRoomText ? null : text.ToUpperInvariant();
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
        _settings.UseRoomLabels = _useRooms.Checked;
        _settings.CreateThresholds = _thresholds.Checked;
        _settings.ThresholdCode = FixedThresholdCode();
        _settings.ThresholdThicknessCm = (double)_thresholdThickness.Value;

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

    private static GroupBox Group(string text) => new()
    {
        Text = text,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Padding = new Padding(10)
    };
}
