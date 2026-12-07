using Autodesk.Revit.DB;
using Control = System.Windows.Forms.Control;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Revit.Floors;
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
    private readonly LengthBox _buildUp = new(0, 500, 0);
    private readonly LengthBox _minScreed = new(0, 200, 0);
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
    private const string SwingRoomText = "(finish of the room the door opens into)";

    private readonly CheckBox _useRooms = new()
    {
        Text = "Apply room finish labels to the whole room",
        AutoSize = true
    };

    private readonly Label _roomsNote = new()
    {
        AutoSize = true,
        ForeColor = System.Drawing.Color.Firebrick,
        Margin = new Padding(20, 0, 3, 6)
    };

    private readonly CheckBox _thresholds = new() { Text = "Create thresholds under doors and openings", AutoSize = true };
    private readonly ComboBox _thresholdCode = new() { DropDownStyle = ComboBoxStyle.DropDown, Width = 230 };
    private readonly LengthBox _thresholdThickness = new(5, 200, 10);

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
        _buildUp.ValueMm = settings.BuildUpDepthCm * 10.0;
        _minScreed.ValueMm = settings.MinScreedCm * 10.0;
        _useRooms.Checked = settings.UseRoomLabels;
        _thresholds.Checked = settings.CreateThresholds;
        _thresholdThickness.ValueMm = settings.ThresholdThicknessCm * 10.0;
    }

    /// <inheritdoc />
    public ImportSettingsPage Page => ImportSettingsPage.Floors;

    /// <inheritdoc />
    public IReadOnlyList<Control> CreateControls(ImportSettingsContext context)
    {
        // The types the import made are left out of the lists: the import copies the type each was made from.
        IReadOnlyList<string> allTypes = FloorTypeNames(context.Document);
        IReadOnlyList<string> types = allTypes.Where(t => !MadeByImport(t, allTypes)).ToList();
        Units units = context.Document.GetUnits();
        foreach (LengthBox box in new[] { _buildUp, _minScreed, _thresholdThickness })
            box.UseUnits(units);

        _slabType.Items.Add(DefaultTypeText);
        foreach (string type in types)
            _slabType.Items.Add(type);
        string? slabType = ShownType(_settings.SlabTypeKey, allTypes, types);
        _slabType.SelectedIndex = slabType is null ? 0 : _slabType.Items.IndexOf(slabType);

        var codeColumn = new DataGridViewTextBoxColumn { HeaderText = "Finish Code", ReadOnly = true, FillWeight = 40 };
        var typeColumn = new DataGridViewComboBoxColumn
        {
            HeaderText = "Based on Floor Type",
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
            string shown = ShownType(key, allTypes, types) ?? DefaultTypeText;
            _finishTypes.Rows.Add(code, shown);
        }

        _heightsGroup = Group("Heights and Slab Type");
        var heights = new TableLayoutPanel { ColumnCount = 2, RowCount = 4, AutoSize = true, Dock = DockStyle.Fill };
        heights.Controls.Add(Text("Floor build-up (slab top to finished floor):"), 0, 0);
        heights.Controls.Add(_buildUp, 1, 0);
        heights.Controls.Add(Text("Minimum screed thickness:"), 0, 1);
        heights.Controls.Add(_minScreed, 1, 1);
        heights.Controls.Add(Text("Slab type:"), 0, 2);
        heights.Controls.Add(_slabType, 0, 3);
        heights.SetColumnSpan(_slabType, 2);
        _heightsGroup.Controls.Add(heights);

        _finishGroup = Group("Finish Types");
        var finishes = new TableLayoutPanel { ColumnCount = 1, RowCount = 2, AutoSize = true, Dock = DockStyle.Fill };
        finishes.Controls.Add(Text(
            "Finish and screed are created as one floor, based on the floor type of its code.\n" +
            "The * row applies to codes without their own row."), 0, 0);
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

        _roomsGroup = Group("Rooms and Thresholds");
        var rooms = new TableLayoutPanel { ColumnCount = 1, RowCount = 4, AutoSize = true, Dock = DockStyle.Fill };
        rooms.Controls.Add(_useRooms, 0, 0);
        rooms.Controls.Add(_roomsNote, 0, 1);
        rooms.Controls.Add(_thresholds, 0, 2);
        var threshold = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, AutoSize = true, Margin = new Padding(20, 0, 3, 3) };
        threshold.Controls.Add(Text("Threshold finish:"), 0, 0);
        threshold.Controls.Add(_thresholdCode, 1, 0);
        threshold.Controls.Add(Text("Threshold thickness:"), 0, 1);
        threshold.Controls.Add(_thresholdThickness, 1, 1);
        rooms.Controls.Add(threshold, 0, 3);
        _roomsGroup.Controls.Add(rooms);

        Refresh(context);
        // The finish codes belong to a drawing and a project: the default settings leave them out.
        return context.DrawingLoaded
            ? new Control[] { _heightsGroup, _finishGroup, _roomsGroup }
            : new Control[] { _heightsGroup, _roomsGroup };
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
            : "Rooms are bounded by walls. Import the walls first, or together with the floors.";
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
        _settings.BuildUpDepthCm = _buildUp.ValueMm / 10.0;
        _settings.MinScreedCm = _minScreed.ValueMm / 10.0;
        _settings.SlabTypeKey = _slabType.SelectedItem is string slab && slab != DefaultTypeText ? slab : null;
        _settings.UseRoomLabels = _useRooms.Checked;
        _settings.CreateThresholds = _thresholds.Checked;
        _settings.ThresholdCode = FixedThresholdCode();
        _settings.ThresholdThicknessCm = _thresholdThickness.ValueMm / 10.0;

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

    /// <summary>
    /// Whether the import made a floor type: its name is one <see cref="FloorTypeNaming"/> makes and
    /// the type in its brackets is in the project (so a type of the user's own that merely looks alike stays).
    /// </summary>
    private static bool MadeByImport(string name, IReadOnlyList<string> allTypes) =>
        FloorTypeNaming.TemplateChain(name) is { Count: > 0 } chain &&
        allTypes.Contains(chain[0], StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The listed type a saved type key is shown as. A type the import made is shown as the type it
    /// was made from, which the import copies in its place; <c>null</c> when the list has neither.
    /// </summary>
    private static string? ShownType(string? key, IReadOnlyList<string> allTypes, IReadOnlyList<string> listed)
    {
        if (key is null)
            return null;

        string type = key;
        foreach (string template in FloorTypeNaming.TemplateChain(key))
        {
            if (!allTypes.Contains(template, StringComparer.OrdinalIgnoreCase))
                break;
            type = template;
        }

        return listed.FirstOrDefault(t => string.Equals(t, type, StringComparison.OrdinalIgnoreCase));
    }

    private static Label Text(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(3, 6, 3, 3) };

    private static GroupBox Group(string text) => new()
    {
        Text = text,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Padding = new Padding(10)
    };
}
