using Plan2BIM.Core.Openings;
using Plan2BIM.Revit.Openings;
using System.Drawing;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// The door, window and opening groups of the settings dialog: the default heights and the
/// opening type map. When a drawing is loaded, every door and window <c>TYPE</c> code found in it is
/// listed first (with its count and sizes), so each code can be given a Revit type; rows of the
/// saved map that are not in the drawing (for example <c>*</c>) follow. The Revit type is picked by
/// right-clicking (or double-clicking) the cell, which lists the types loaded in the project; the
/// map can also be loaded from and saved to a file (<see cref="OpeningTypeMapFile"/>). The default door
/// and window types (the <c>*</c> rows) are chosen in two lists under the table. In the default
/// settings the table is left out: the group shows the standard type file and the default types.
/// </summary>
internal sealed class OpeningTypeMapEditor
{
    /// <summary>File name of the door and window type map in the folder of the default settings.</summary>
    private const string TypeMapFileName = "OpeningTypes.txt";

    private const int CategoryColumn = 0;
    private const int CodeColumn = 1;
    private const int CountColumn = 2;
    private const int SizesColumn = 3;
    private const int TypeColumn = 4;
    private const string NoCodeText = "(no TYPE)";
    private const string NoDefaultText = "(none)";

    private readonly IReadOnlyList<string> _doorTypes;
    private readonly IReadOnlyList<string> _windowTypes;
    private IReadOnlyList<OpeningCodeUsage> _usages;
    private readonly OpeningImportSettings _settings;
    private readonly DataGridView _grid = new()
    {
        Width = 560,
        Height = 220,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = true,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.CellSelect,
        BackgroundColor = SystemColors.Window,
        RowHeadersWidth = 28
    };

    private readonly ContextMenuStrip _typeMenu = new();
    private readonly Label _filePath = new()
    {
        AutoSize = false,
        Width = 300,
        AutoEllipsis = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 7, 6, 3)
    };
    private readonly ComboBox _defaultDoor = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 380 };
    private readonly ComboBox _defaultWindow = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 380 };
    private bool _syncingDefaults;

    /// <summary>Map the rows were filled from; keeps the entries of codes not in this drawing.</summary>
    private OpeningTypeMap _baseMap = OpeningTypeMap.Empty;
    private readonly LengthBox _doorHeight = CreateHeightInput(10);
    private readonly LengthBox _windowHeight = CreateHeightInput(10);
    private readonly LengthBox _windowSill = CreateHeightInput(0);
    private readonly LengthBox _openingHeight = CreateHeightInput(10);
    private readonly Autodesk.Revit.DB.Units? _units;

    /// <summary>Default door height in centimetres.</summary>
    public double DoorHeightCm => _doorHeight.ValueMm / 10.0;

    /// <summary>Default window height in centimetres.</summary>
    public double WindowHeightCm => _windowHeight.ValueMm / 10.0;

    /// <summary>Default window sill height in centimetres.</summary>
    public double WindowSillCm => _windowSill.ValueMm / 10.0;

    /// <summary>Default empty opening height in centimetres.</summary>
    public double EmptyOpeningHeightCm => _openingHeight.ValueMm / 10.0;

    /// <summary>The "Default heights" group.</summary>
    public GroupBox HeightsGroup { get; }

    /// <summary>The "Door and window types" group: the type table and the file buttons.</summary>
    public GroupBox TypesGroup { get; }

    /// <summary>Builds the groups from the session opening settings.</summary>
    /// <param name="settings">Session opening settings: the type map, the heights and the last map file.</param>
    /// <param name="doorTypes">Loaded door types as <c>Family::Type</c> keys.</param>
    /// <param name="windowTypes">Loaded window types as <c>Family::Type</c> keys.</param>
    /// <param name="usages">Codes of the chosen categories found in the loaded drawing; empty when no drawing is loaded.</param>
    /// <param name="units">Units of the project: the heights and the sizes are shown in its length units; <c>null</c> for millimetres.</param>
    /// <param name="defaultsOnly">
    /// Whether only the default settings are edited (the Settings command): the type group then shows
    /// the standard type file and the default door and window types, without the code table.
    /// </param>
    public OpeningTypeMapEditor(
        OpeningImportSettings settings,
        IReadOnlyList<string> doorTypes,
        IReadOnlyList<string> windowTypes,
        IReadOnlyList<OpeningCodeUsage> usages,
        Autodesk.Revit.DB.Units? units = null,
        bool defaultsOnly = false)
    {
        _units = units;
        if (units is not null)
        {
            foreach (LengthBox box in new[] { _doorHeight, _windowHeight, _windowSill, _openingHeight })
                box.UseUnits(units);
        }

        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _doorTypes = doorTypes ?? throw new ArgumentNullException(nameof(doorTypes));
        _windowTypes = windowTypes ?? throw new ArgumentNullException(nameof(windowTypes));
        _usages = usages ?? throw new ArgumentNullException(nameof(usages));

        HeightsGroup = Group("Default Heights");
        var heightLayout = new TableLayoutPanel { ColumnCount = 4, RowCount = 3, AutoSize = true, Dock = DockStyle.Fill };
        var heightNote = new Label
        {
            Text = "Used when a block has no height attribute. Measured from the finished floor.",
            AutoSize = true,
            Margin = new Padding(3, 3, 3, 6)
        };
        heightLayout.Controls.Add(heightNote, 0, 0);
        heightLayout.SetColumnSpan(heightNote, 4);
        AddLabeled(heightLayout, "Door height:", _doorHeight, 0, 1);
        AddLabeled(heightLayout, "Opening height:", _openingHeight, 2, 1);
        AddLabeled(heightLayout, "Window height:", _windowHeight, 0, 2);
        AddLabeled(heightLayout, "Window sill height:", _windowSill, 2, 2);
        HeightsGroup.Controls.Add(heightLayout);

        var category = new DataGridViewComboBoxColumn
        {
            HeaderText = "Category",
            FillWeight = 14,
            FlatStyle = FlatStyle.Flat
        };
        category.Items.AddRange(nameof(OpeningCategory.Door), nameof(OpeningCategory.Window));
        _grid.Columns.Add(category);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Code (TYPE)", FillWeight = 14 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "In Drawing", FillWeight = 9, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Sizes in Drawing", FillWeight = 21, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Revit Type (Family::Type)", FillWeight = 42 });
        _grid.CellMouseDown += OnCellMouseDown;
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == TypeColumn)
                ShowTypeMenu(e.RowIndex, _grid.PointToClient(Cursor.Position));
        };
        _grid.CellFormatting += OnCellFormatting;
        _grid.CellPainting += OnCellPainting;
        _grid.CellValueChanged += (_, _) => _grid.Invalidate(); // a changed (no TYPE) row changes the hints
        _grid.UserDeletingRow += (_, e) =>
        {
            // The rows are the codes of the drawing: deleting one only clears its type.
            if (e.Row is not null)
                e.Row.Cells[TypeColumn].Value = string.Empty;
            e.Cancel = true;
        };
        _grid.DataError += (_, e) => e.ThrowException = false;

        var fileButtons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 4, 0, 0) };
        var load = new Button { Text = "Load from File...", AutoSize = true };
        var save = new Button { Text = "Save to File...", AutoSize = true };
        fileButtons.Controls.Add(load);
        fileButtons.Controls.Add(save);
        load.Click += (_, _) => LoadFromFile();
        save.Click += (_, _) => SaveToFile();

        TypesGroup = Group(defaultsOnly ? "Standard Door and Window Types" : "Door and Window Types");
        var typesLayout = new TableLayoutPanel { ColumnCount = 1, RowCount = 4, AutoSize = true, Dock = DockStyle.Fill };
        if (!defaultsOnly)
            typesLayout.Controls.Add(new Label
        {
            Text = "Right-click or double-click a Revit Type cell to select a loaded type.\n" +
                   "If the drawing size differs, the type is duplicated and resized.",
            AutoSize = true,
            Margin = new Padding(3, 3, 3, 6)
        }, 0, 0);
        if (!defaultsOnly)
            typesLayout.Controls.Add(_grid, 0, 1);

        // The defaults are the "*" rows of the map: codes without a type of their own use them.
        var defaults = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
        foreach (ComboBox combo in new[] { _defaultDoor, _defaultWindow })
        {
            combo.Items.Add(NoDefaultText);
            combo.Items.AddRange((combo == _defaultWindow ? _windowTypes : _doorTypes).Cast<object>().ToArray());
            combo.SelectedIndex = 0;
        }

        AddLabeled(defaults, "Default door type:", _defaultDoor, 0, 0);
        AddLabeled(defaults, "Default window type:", _defaultWindow, 0, 1);
        _defaultDoor.SelectedIndexChanged += (_, _) => OnDefaultChanged(OpeningCategory.Door);
        _defaultWindow.SelectedIndexChanged += (_, _) => OnDefaultChanged(OpeningCategory.Window);
        _grid.CellValueChanged += (_, e) => OnTypeCellChanged(e);

        if (defaultsOnly)
        {
            // The standard file first: its * rows give the default types, which can be changed below.
            var choose = new Button { Text = "Choose File...", AutoSize = true };
            var clear = new Button { Text = "Clear", AutoSize = true };
            choose.Click += (_, _) => LoadFromFile();
            clear.Click += (_, _) => ClearFile();
            var fileRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            _filePath.Text = FileText(_settings.TypeMapFilePath);
            fileRow.Controls.Add(_filePath);
            fileRow.Controls.Add(choose);
            fileRow.Controls.Add(clear);
            var fileLayout = new TableLayoutPanel { ColumnCount = 2, RowCount = 1, AutoSize = true, Margin = Padding.Empty };
            AddLabeled(fileLayout, "Type map file:", fileRow, 0, 0);
            typesLayout.Controls.Add(fileLayout, 0, 0);
            typesLayout.Controls.Add(defaults, 0, 1);
            typesLayout.Controls.Add(new Label
            {
                Text = "The TYPE codes of a drawing are assigned to project types during import.",
                AutoSize = true,
                ForeColor = SettingsTheme.MutedText,
                Margin = new Padding(3, 6, 3, 0)
            }, 0, 2);
        }
        else
        {
            typesLayout.Controls.Add(defaults, 0, 2);
            typesLayout.Controls.Add(fileButtons, 0, 3);
        }

        TypesGroup.Controls.Add(typesLayout);

        _doorHeight.ValueMm = _settings.DoorHeightCm * 10.0;
        _windowHeight.ValueMm = _settings.WindowHeightCm * 10.0;
        _windowSill.ValueMm = _settings.WindowSillCm * 10.0;
        _openingHeight.ValueMm = _settings.EmptyOpeningHeightCm * 10.0;
        FillRows(_settings.TypeMap);
    }

    /// <summary>
    /// Lists the codes of other usages (the chosen categories changed); types already given to
    /// codes are kept.
    /// </summary>
    /// <param name="usages">Codes of the chosen categories found in the drawing.</param>
    public void SetUsages(IReadOnlyList<OpeningCodeUsage> usages)
    {
        if (usages.SequenceEqual(_usages))
            return;

        OpeningTypeMap map = TryReadMap(out OpeningTypeMap read, out _) ? read : _baseMap;
        _usages = usages;
        FillRows(map);
    }

    /// <summary>The codes of the drawing that have no Revit type in <paramref name="map"/>.</summary>
    /// <param name="map">Map read with <see cref="TryReadMap"/>.</param>
    public IReadOnlyList<OpeningCodeUsage> Unmapped(OpeningTypeMap map) => OpeningTypeMapRows.Unmapped(map, _usages);

    /// <summary>Owner of the message and file dialogs.</summary>
    private IWin32Window? OwnerWindow => _grid.FindForm();

    /// <summary>One line per usage, for example <c>Door 2 (3 pcs)</c>.</summary>
    internal static string DescribeUsages(IEnumerable<OpeningCodeUsage> usages) =>
        string.Join("\n", usages.Select(u =>
            $"  {u.Category} {(u.Code.Length == 0 ? NoCodeText : u.Code)} ({u.Count} pcs)"));

    /// <summary>Replaces the grid rows: one row per door and window code of the drawing, typed from <paramref name="map"/>.</summary>
    private void FillRows(OpeningTypeMap map)
    {
        _baseMap = map;
        _grid.Rows.Clear();
        foreach (OpeningTypeMapRow row in OpeningTypeMapRows.Build(map, _usages))
        {
            int index = _grid.Rows.Add(
                row.Category.ToString(),
                row.Code,
                row.FromDrawing ? row.CountInDrawing.ToString() : string.Empty,
                FormatSizes(row.Sizes),
                row.TypeKey ?? string.Empty);

            DataGridViewRow gridRow = _grid.Rows[index];
            gridRow.Tag = row;
            // The rows are the codes of the drawing: only the Revit type is edited.
            gridRow.Cells[CategoryColumn].ReadOnly = true;
            gridRow.Cells[CodeColumn].ReadOnly = true;
            gridRow.Cells[CategoryColumn].Style.BackColor = SystemColors.Control;
            gridRow.Cells[CodeColumn].Style.BackColor = SystemColors.Control;
        }

        SelectDefault(OpeningCategory.Door, map.DefaultOf(OpeningCategory.Door));
        SelectDefault(OpeningCategory.Window, map.DefaultOf(OpeningCategory.Window));
    }

    /// <summary>
    /// Reads the rows into a map, merged with the entries of the codes that are not listed (see
    /// <see cref="OpeningTypeMapRows.Merge"/>). Rows without a Revit type are skipped; a
    /// <c>(no TYPE)</c> row is stored as the <c>*</c> entry of its category.
    /// </summary>
    /// <param name="map">The map read.</param>
    /// <param name="error">What is wrong with the rows; <c>null</c> when they are read.</param>
    /// <param name="commitEdit">Whether the cell being edited is committed first; <c>false</c> for the checks that run while it is edited.</param>
    public bool TryReadMap(out OpeningTypeMap map, out string? error, bool commitEdit = true)
    {
        if (commitEdit)
            _grid.EndEdit();
        var entries = new List<OpeningTypeMapEntry>();
        error = null;
        map = OpeningTypeMap.Empty;

        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.IsNewRow)
                continue;

            string type = CellText(row, TypeColumn);
            if (type.Length == 0)
                continue;

            string categoryText = CellText(row, CategoryColumn);
            string code = CellText(row, CodeColumn);
            int line = row.Index + 1;
            if (!Enum.TryParse(categoryText, ignoreCase: true, out OpeningCategory category) ||
                category == OpeningCategory.EmptyOpening)
            {
                error = $"Row {line}: choose Door or Window.";
                return false;
            }

            if (!OpeningTypeKey.TryParse(type, out _))
            {
                error = $"Row {line}: choose a Revit type (right-click the cell).";
                return false;
            }

            entries.Add(new OpeningTypeMapEntry(category, OpeningTypeMapRows.MapCode(code), type));
        }

        map = OpeningTypeMapRows.Merge(_baseMap, _usages, entries)
            .WithDefault(OpeningCategory.Door, ComboValue(_defaultDoor))
            .WithDefault(OpeningCategory.Window, ComboValue(_defaultWindow));
        return true;
    }

    /// <summary>Selects the clicked cell and opens the type menu for a right-click on the type column.</summary>
    private void OnCellMouseDown(object? sender, DataGridViewCellMouseEventArgs e)
    {
        if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.ColumnIndex < 0)
            return;

        _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
        if (e.ColumnIndex != TypeColumn)
            return;

        Rectangle cell = _grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
        ShowTypeMenu(e.RowIndex, new Point(cell.Left + e.X, cell.Top + e.Y));
    }

    /// <summary>
    /// Shows the loaded types of the row's category, grouped by family; choosing one writes its key
    /// into the cell.
    /// </summary>
    private void ShowTypeMenu(int rowIndex, Point location)
    {
        _grid.EndEdit();
        DataGridViewRow row = _grid.Rows[rowIndex];
        if (row.Cells[TypeColumn].ReadOnly)
            return;

        bool window = IsWindowRow(row);
        IReadOnlyList<string> keys = window ? _windowTypes : _doorTypes;

        _typeMenu.Items.Clear();
        if (keys.Count == 0)
        {
            _typeMenu.Items.Add(new ToolStripMenuItem(
                window ? "No window types are loaded in the project" : "No door types are loaded in the project")
            { Enabled = false });
        }

        foreach (IGrouping<string, OpeningTypeKey> family in keys
                     .Select(k => OpeningTypeKey.TryParse(k, out OpeningTypeKey? key) ? key : null)
                     .OfType<OpeningTypeKey>()
                     .GroupBy(k => k.FamilyName ?? string.Empty))
        {
            var familyItem = new ToolStripMenuItem(family.Key.Length == 0 ? "(no family)" : family.Key);
            foreach (OpeningTypeKey key in family)
            {
                string value = key.ToString();
                familyItem.DropDownItems.Add(new ToolStripMenuItem(key.TypeName, null,
                    (_, _) => row.Cells[TypeColumn].Value = value));
            }

            _typeMenu.Items.Add(familyItem);
        }

        _typeMenu.Items.Add(new ToolStripSeparator());
        _typeMenu.Items.Add(new ToolStripMenuItem("Clear", null, (_, _) => row.Cells[TypeColumn].Value = string.Empty));
        _typeMenu.Show(_grid, location);
    }

    /// <summary>Shows <c>(no TYPE)</c> for empty drawing codes and type keys that are not loaded in red.</summary>
    private void OnCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
    {
        if (e.RowIndex < 0 || _grid.Rows[e.RowIndex].IsNewRow || e.CellStyle is null)
            return;

        DataGridViewRow row = _grid.Rows[e.RowIndex];
        if (e.ColumnIndex == CodeColumn && row.Tag is OpeningTypeMapRow { FromDrawing: true } && CellText(row, CodeColumn).Length == 0)
        {
            e.Value = NoCodeText;
            e.FormattingApplied = true;
            return;
        }

        if (e.ColumnIndex != TypeColumn)
            return;

        string type = CellText(row, TypeColumn);
        if (type.Length == 0)
            return;

        bool window = IsWindowRow(row);
        bool loaded = OpeningTypeKey.TryParse(type, out OpeningTypeKey? key) && key is not null &&
                      (window ? _windowTypes : _doorTypes).Any(k =>
                          OpeningTypeKey.TryParse(k, out OpeningTypeKey? candidate) && candidate is not null &&
                          key.Matches(candidate.FamilyName ?? string.Empty, candidate.TypeName));

        e.CellStyle.ForeColor = loaded ? _grid.DefaultCellStyle.ForeColor : Color.Firebrick;
        row.Cells[TypeColumn].ToolTipText = loaded ? string.Empty : "This type is not loaded in the project.";
    }

    /// <summary>
    /// Paints a hint in the empty type cell of a drawing row: the default type it falls back to (grey),
    /// or that it is not mapped (red). Only painted, so the cell value stays empty while editing.
    /// </summary>
    private void OnCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.ColumnIndex != TypeColumn || e.RowIndex < 0 || e.Graphics is null ||
            _grid.Rows[e.RowIndex].IsNewRow || _grid.Rows[e.RowIndex].Tag is not OpeningTypeMapRow { FromDrawing: true })
            return;

        DataGridViewRow row = _grid.Rows[e.RowIndex];
        bool editing = _grid.IsCurrentCellInEditMode && _grid.CurrentCell == row.Cells[TypeColumn];
        if (editing || CellText(row, TypeColumn).Length > 0)
            return;

        string? fallback = FindDefaultType(IsWindowRow(row) ? OpeningCategory.Window : OpeningCategory.Door);
        string hint = fallback is null ? "(not mapped: right-click to assign)" : $"(default: {fallback})";
        Color color = fallback is null ? Color.Firebrick : SystemColors.GrayText;

        e.Paint(e.CellBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
        TextRenderer.DrawText(e.Graphics, hint, e.CellStyle?.Font ?? _grid.Font, e.CellBounds, color,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        e.Handled = true;
    }

    /// <summary>
    /// The type that codes without their own type fall back to: the default type list of the
    /// category (the <c>*</c> entry, kept in step with the <c>(no TYPE)</c> row).
    /// </summary>
    private string? FindDefaultType(OpeningCategory category) => ComboValue(DefaultCombo(category));

    /// <summary>The default type list of a category.</summary>
    private ComboBox DefaultCombo(OpeningCategory category) =>
        category == OpeningCategory.Window ? _defaultWindow : _defaultDoor;

    /// <summary>The type key chosen in a default type list; <c>null</c> for none.</summary>
    private static string? ComboValue(ComboBox combo) =>
        combo.SelectedIndex > 0 ? combo.SelectedItem as string : null;

    /// <summary>Selects a type key in a default type list, adding it when it is not loaded.</summary>
    private void SelectDefault(OpeningCategory category, string? typeKey)
    {
        ComboBox combo = DefaultCombo(category);
        _syncingDefaults = true;
        try
        {
            if (string.IsNullOrWhiteSpace(typeKey))
            {
                combo.SelectedIndex = 0;
                return;
            }

            int index = combo.Items.Cast<object>().ToList()
                .FindIndex(i => string.Equals(i as string, typeKey, StringComparison.OrdinalIgnoreCase));
            if (index < 0)
                index = combo.Items.Add(typeKey);
            combo.SelectedIndex = index;
        }
        finally
        {
            _syncingDefaults = false;
        }
    }

    /// <summary>
    /// A changed default type list: the <c>(no TYPE)</c> row of its category, which is the same
    /// default, takes the type too, and the hints of the empty cells change.
    /// </summary>
    private void OnDefaultChanged(OpeningCategory category)
    {
        if (_syncingDefaults)
            return;

        _syncingDefaults = true;
        try
        {
            foreach (DataGridViewRow row in _grid.Rows)
            {
                if (row.Tag is OpeningTypeMapRow { FromDrawing: true } && CellText(row, CodeColumn).Length == 0 &&
                    (IsWindowRow(row) ? OpeningCategory.Window : OpeningCategory.Door) == category)
                    row.Cells[TypeColumn].Value = ComboValue(DefaultCombo(category)) ?? string.Empty;
            }
        }
        finally
        {
            _syncingDefaults = false;
        }

        _grid.Invalidate();
    }

    /// <summary>A changed type cell of a <c>(no TYPE)</c> row sets the default type list of its category.</summary>
    private void OnTypeCellChanged(DataGridViewCellEventArgs e)
    {
        if (_syncingDefaults || e.RowIndex < 0 || e.ColumnIndex != TypeColumn)
            return;

        DataGridViewRow row = _grid.Rows[e.RowIndex];
        if (row.Tag is not OpeningTypeMapRow { FromDrawing: true } || CellText(row, CodeColumn).Length != 0)
            return;

        string type = CellText(row, TypeColumn);
        SelectDefault(IsWindowRow(row) ? OpeningCategory.Window : OpeningCategory.Door, type.Length == 0 ? null : type);
    }

    /// <summary>Loads a type map file; the drawing codes stay listed and get the types from the file.</summary>
    private void LoadFromFile()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Load Door and Window Type Map",
            Filter = "Type map files (*.txt;*.csv)|*.txt;*.csv|All files (*.*)|*.*",
            CheckFileExists = true,
            FileName = _settings.TypeMapFilePath ?? ImportSettings.SettingsFile(TypeMapFileName)
        };

        if (dialog.ShowDialog(OwnerWindow) != DialogResult.OK)
            return;

        try
        {
            OpeningTypeMapReadResult result = OpeningTypeMapFile.Read(dialog.FileName);
            FillRows(result.Map);
            _settings.TypeMapFilePath = dialog.FileName;
            _filePath.Text = FileText(dialog.FileName);

            if (result.Errors.Count > 0)
            {
                string errors = string.Join(Environment.NewLine, result.Errors.Take(10));
                string more = result.Errors.Count > 10 ? $"{Environment.NewLine}+{result.Errors.Count - 10} more" : string.Empty;
                MessageBox.Show(OwnerWindow, $"Some lines were skipped:{Environment.NewLine}{errors}{more}",
                    ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(OwnerWindow, $"The file could not be read:\n{ex.Message}", ProductInfo.Name,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>No standard type file: only the default door and window types are kept.</summary>
    private void ClearFile()
    {
        string? door = FindDefaultType(OpeningCategory.Door);
        string? window = FindDefaultType(OpeningCategory.Window);
        FillRows(OpeningTypeMap.Empty.WithDefault(OpeningCategory.Door, door).WithDefault(OpeningCategory.Window, window));
        _settings.TypeMapFilePath = null;
        _filePath.Text = FileText(null);
    }

    /// <summary>The text of the file row: the file path, or that there is none.</summary>
    private static string FileText(string? path) => string.IsNullOrWhiteSpace(path) ? "(none)" : path;

    /// <summary>Saves the rows that have a Revit type to a type map file.</summary>
    private void SaveToFile()
    {
        if (!TryReadMap(out OpeningTypeMap map, out string? error))
        {
            MessageBox.Show(OwnerWindow, error, ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Save Door and Window Type Map",
            Filter = "Type map files (*.txt)|*.txt|CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            FileName = _settings.TypeMapFilePath ?? ImportSettings.SettingsFile(TypeMapFileName)
        };

        if (dialog.ShowDialog(OwnerWindow) != DialogResult.OK)
            return;

        try
        {
            OpeningTypeMapFile.Write(dialog.FileName, map);
            _settings.TypeMapFilePath = dialog.FileName;
        }
        catch (Exception ex)
        {
            MessageBox.Show(OwnerWindow, $"The file could not be saved:\n{ex.Message}", ProductInfo.Name,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>Whether the row's category is Window.</summary>
    private static bool IsWindowRow(DataGridViewRow row) =>
        string.Equals(CellText(row, CategoryColumn), nameof(OpeningCategory.Window), StringComparison.OrdinalIgnoreCase);

    /// <summary>Trimmed text of a cell (empty when the cell has no value).</summary>
    private static string CellText(DataGridViewRow row, int column) =>
        Convert.ToString(row.Cells[column].Value)?.Trim() ?? string.Empty;

    /// <summary>A height input in the project units, from <paramref name="minimumMm"/> to 100 m.</summary>
    private static LengthBox CreateHeightInput(double minimumMm) => new(minimumMm, 100000, 1000) { Width = 90 };

    /// <summary>
    /// The sizes of the drawing (<c>900x2100, 1000x2100</c>, in millimetres) in the project units,
    /// for example <c>2' 11" x 6' 11"</c>; text that is not a size is kept.
    /// </summary>
    private string FormatSizes(string sizes) =>
        string.Join(", ", sizes.Split(", ", StringSplitOptions.RemoveEmptyEntries).Select(size =>
        {
            List<double?> mm = size.Split('x')
                .Select(p => double.TryParse(p, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out double v) ? v : (double?)null)
                .ToList();
            return mm.Count == 2 && mm.All(v => v is not null)
                ? $"{LengthBox.Format(_units, mm[0]!.Value)} x {LengthBox.Format(_units, mm[1]!.Value)}"
                : size;
        }));

    /// <summary>A group box of the page.</summary>
    private static GroupBox Group(string text) => new()
    {
        Text = text,
        AutoSize = true,
        AutoSizeMode = AutoSizeMode.GrowAndShrink,
        Padding = new Padding(10)
    };

    /// <summary>Adds a label and an input to a table layout row.</summary>
    private static void AddLabeled(TableLayoutPanel layout, string text, Control input, int column, int row)
    {
        layout.Controls.Add(new Label
        {
            Text = text,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(3, 7, 10, 3)
        }, column, row);
        layout.Controls.Add(input, column + 1, row);
    }
}
