using System.IO;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Layers;
using System.Drawing;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// The Layers page: every layer of the drawing that Plan2BIM does not read under its own name,
/// with how many elements it holds and what it is read as (<see cref="LayerMap"/>). A drawing on
/// Plan2BIM layer names has nothing here. The choices are kept for the session and can be loaded
/// from and saved to a file. In the default settings the page shows the user layer map instead:
/// its file, read for every import, and its rules, which are written back to the file when changed.
/// </summary>
internal sealed class LayerSettingsSection : IImportSettingsSection, IChecklistItem
{
    /// <summary>The choice of a layer left out on purpose (<see cref="LayerMapRule.NotReadTarget"/>).</summary>
    private const string NotRead = "Ignore";
    private const int LayerColumn = 0;
    private const int CountColumn = 1;
    private const int TargetColumn = 2;
    private const int MaxVisibleRows = 12;

    private readonly LayerImportSettings _settings;
    private IReadOnlyList<LayerCount> _layers;
    private readonly bool _drawingLoaded;
    private readonly string? _reloadText;
    private LayerMap _base;

    /// <summary>The rules as the user layer map file holds them: the default settings write the file when they differ.</summary>
    private LayerMap _fileMap;

    private readonly DataGridView _grid = new()
    {
        Width = 560,
        AllowUserToAddRows = false,
        AllowUserToDeleteRows = false,
        AllowUserToResizeRows = false,
        AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
        SelectionMode = DataGridViewSelectionMode.CellSelect,
        BackgroundColor = SystemColors.Window,
        RowHeadersVisible = false,
        ScrollBars = ScrollBars.Vertical
    };
    private readonly ContextMenuStrip _targetMenu = new();
    private readonly Label _intro = new() { AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(3, 3, 3, 6) };
    private readonly Label _filePath = new()
    {
        AutoSize = false,
        Width = 300,
        AutoEllipsis = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(3, 7, 6, 3)
    };

    /// <summary>Where the default settings keep the user layer map when the user has not chosen a file.</summary>
    private static string DefaultUserMapPath => ImportSettings.SettingsFile(UserMapFileName);

    /// <summary>File name of the user layer map in the folder of the default settings.</summary>
    private const string UserMapFileName = "UserLayerMap.txt";

    /// <summary>Creates the section.</summary>
    /// <param name="settings">Session layer settings: the choices shown first, and where the confirmed choices are stored.</param>
    /// <param name="contents">Elements per layer of the drawing; empty when the dialog is opened without a drawing.</param>
    /// <param name="reloadText">Text of the button that reads the drawing again (for example <c>Reload link</c>); <c>null</c> for no button.</param>
    public LayerSettingsSection(LayerImportSettings settings, IReadOnlyList<LayerCount> contents, string? reloadText = null)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        _reloadText = reloadText;
        ArgumentNullException.ThrowIfNull(contents);
        _drawingLoaded = contents.Count > 0;
        _base = settings.Map;
        _fileMap = settings.Map;

        // With a drawing: its layers that Plan2BIM does not read under their own names. Without
        // one: the layers of the session choices, so they can be changed or saved.
        _layers = _drawingLoaded
            ? LayerReport.Unread(contents, LayerRules.Default)
            : settings.Map.Rules.Select(r => new LayerCount(r.Pattern, 0)).ToList();
    }

    /// <summary>Raised when a choice changes, so the navigation can show the new summary.</summary>
    public event EventHandler? Changed;

    /// <summary>Raised when the user asks to read the drawing again after changing it.</summary>
    public event EventHandler? ReloadRequested;

    /// <summary>Short summary for the navigation, for example <c>1 mapped · 1 not read</c>.</summary>
    public string Detail
    {
        get
        {
            if (_layers.Count == 0)
                return _drawingLoaded ? "No mapping required" : "No user layer map";
            List<string?> targets = _grid.Rows.Count == _layers.Count
                ? _grid.Rows.Cast<DataGridViewRow>().Select(TargetOf).ToList()
                : _layers.Select(l => CurrentTarget(_base, l.Layer)).ToList();
            int notRead = targets.Count(t => t == LayerMapRule.NotReadTarget);
            int undecided = targets.Count(t => t is null);
            int mapped = targets.Count - notRead - undecided;
            return string.Join(" · ", new[]
            {
                undecided > 0 && _drawingLoaded ? $"{undecided} unmapped" : null,
                mapped > 0 ? $"{mapped} mapped" : null,
                notRead > 0 ? $"{notRead} ignored" : null
            }.Where(p => p is not null));
        }
    }

    /// <inheritdoc />
    public ImportSettingsPage Page => ImportSettingsPage.Layers;

    /// <inheritdoc />
    public IReadOnlyList<Control> CreateControls(ImportSettingsContext context)
    {
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = _drawingLoaded ? "Drawing Layer" : "Layer Name", FillWeight = 40, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Elements", FillWeight = 15, ReadOnly = true, Visible = _drawingLoaded });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Read As", FillWeight = 45 });
        foreach (LayerCount layer in _layers)
            _grid.Rows.Add(layer.Layer, layer.Count > 0 ? layer.Count.ToString() : string.Empty, string.Empty);
        ShowChoices(_base);
        _grid.DataError += (_, e) => e.ThrowException = false;
        _grid.CellPainting += OnCellPainting;
        _grid.KeyDown += (_, e) =>
        {
            // Delete clears the choice, as in the door and window types.
            if (e.KeyCode == Keys.Delete && !_grid.IsCurrentCellInEditMode && _grid.CurrentCell?.ColumnIndex == TargetColumn)
            {
                _grid.CurrentCell.Value = string.Empty;
                e.Handled = true;
            }
        };

        // Like the door and window types: a right-click (or double-click) on a Read as cell offers
        // the choices in a menu, and the choice counts at once; another Plan2BIM layer can be typed.
        _grid.CellMouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.ColumnIndex != TargetColumn)
                return;
            _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            Rectangle cell = _grid.GetCellDisplayRectangle(e.ColumnIndex, e.RowIndex, false);
            ShowTargetMenu(e.RowIndex, new Point(cell.Left + e.X, cell.Top + e.Y));
        };
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == TargetColumn)
                ShowTargetMenu(e.RowIndex, _grid.PointToClient(Cursor.Position));
        };
        _grid.CellValueChanged += (_, e) =>
        {
            if (e.RowIndex >= 0 && e.ColumnIndex == TargetColumn)
                OnChoicesChanged();
        };

        ResizeGrid();
        if (!_drawingLoaded)
            return new Control[] { UserMapGroup() };
        var load = new Button { Text = "Load from File...", AutoSize = true };
        var save = new Button { Text = "Save to File...", AutoSize = true };
        load.Click += (_, _) => LoadFromFile();
        save.Click += (_, _) => SaveToFile();
        var fileButtons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 4, 0, 0) };
        if (_drawingLoaded && _layers.Count > 0)
        {
            var rest = new Button { Text = "Ignore Remaining", AutoSize = true, Margin = new Padding(3, 3, 24, 3) };
            rest.Click += (_, _) => NotReadTheRest();
            fileButtons.Controls.Add(rest);
        }
        fileButtons.Controls.Add(load);
        fileButtons.Controls.Add(save);
        if (_reloadText is not null)
        {
            var reload = new Button { Text = _reloadText, AutoSize = true, Margin = new Padding(24, 3, 3, 3) };
            reload.Click += (_, _) => ReloadRequested?.Invoke(this, EventArgs.Empty);
            fileButtons.Controls.Add(reload);
        }

        _intro.Text = _layers.Count > 0
            ? "These layers do not use Plan2BIM names. Right-click or double-click a Read As cell to assign\n" +
              "a Plan2BIM layer, or choose Ignore to exclude it. A Plan2BIM layer such as WALL-12.5 can also be typed."
            : _drawingLoaded
                ? "All layers use Plan2BIM names. No mapping required."
                : "Open a drawing to map its layers. Choices saved to a file can be loaded here.";

        var group = new GroupBox
        {
            Text = "Layer Mapping",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10),
            Dock = DockStyle.Top
        };
        var layout = new TableLayoutPanel { ColumnCount = 1, RowCount = 4, AutoSize = true, Dock = DockStyle.Fill };
        layout.Controls.Add(_intro, 0, 0);
        layout.Controls.Add(_grid, 0, 1);
        layout.Controls.Add(fileButtons, 0, 2);
        if (_reloadText is not null)
            layout.Controls.Add(new Label
            {
                Text = "After saving changes to the drawing, click Reload to read it again.",
                AutoSize = true,
                MaximumSize = new Size(560, 0),
                ForeColor = SettingsTheme.MutedText,
                Margin = new Padding(3, 2, 3, 0)
            }, 0, 3);
        group.Controls.Add(layout);

        ShowProblems();
        return new Control[] { group };
    }

    /// <inheritdoc />
    public void Refresh(ImportSettingsContext context)
    {
        // The choices apply to every category.
    }

    /// <inheritdoc />
    public bool Confirm(IWin32Window owner, ImportSettingsContext context)
    {
        _grid.EndEdit();
        List<string> problems = Problems().Select(p => $"{p.Layer}: {p.Problem}").ToList();
        if (problems.Count == 0)
            return true;

        MessageBox.Show(owner, "Unknown Plan2BIM layers:\n" + string.Join("\n", problems.Take(10)),
            ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    /// <inheritdoc />
    /// <remarks>
    /// The default settings also write changed rules to the user layer map file (a new file in the
    /// settings folder when none was chosen), so the next imports read them.
    /// </remarks>
    public void Save()
    {
        LayerMap map = CurrentMap();
        _settings.Map = map;
        if (_drawingLoaded || map.Rules.Count == 0 || SameRules(map, _fileMap))
            return;

        string path = _settings.MapFilePath ?? DefaultUserMapPath;
        try
        {
            LayerMapFile.Write(path, map);
            _settings.MapFilePath = path;
            _fileMap = map;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(_grid.FindForm(), $"The user layer map could not be saved to {path}:\n{ex.Message}", ProductInfo.Name,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>Whether two maps hold the same rules in the same order.</summary>
    private static bool SameRules(LayerMap a, LayerMap b) =>
        a.Rules.Select(r => r.ToString()).SequenceEqual(b.Rules.Select(r => r.ToString()));

    /// <summary>
    /// The Layers page of the default settings: the user layer map file, read for every import, and
    /// its rules, which can be changed here.
    /// </summary>
    private GroupBox UserMapGroup()
    {
        var choose = new Button { Text = "Choose File...", AutoSize = true };
        var saveAs = new Button { Text = "Save As...", AutoSize = true };
        var clear = new Button { Text = "Clear", AutoSize = true };
        choose.Click += (_, _) => LoadFromFile();
        saveAs.Click += (_, _) => SaveToFile();
        clear.Click += (_, _) => ClearFile();
        var fileRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        fileRow.Controls.Add(new Label { Text = "Map file:", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 10, 3) });
        fileRow.Controls.Add(_filePath);
        fileRow.Controls.Add(choose);
        fileRow.Controls.Add(saveAs);
        fileRow.Controls.Add(clear);
        ShowUserMapState();

        var group = new GroupBox
        {
            Text = "User Layer Map",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10),
            Dock = DockStyle.Top
        };
        var layout = new TableLayoutPanel { ColumnCount = 1, RowCount = 3, AutoSize = true, Dock = DockStyle.Fill };
        layout.Controls.Add(_intro, 0, 0);
        layout.Controls.Add(fileRow, 0, 1);
        layout.Controls.Add(_grid, 0, 2);
        group.Controls.Add(layout);
        ShowProblems();
        return group;
    }

    /// <summary>The file row and the intro of the user layer map.</summary>
    private void ShowUserMapState()
    {
        _filePath.Text = string.IsNullOrWhiteSpace(_settings.MapFilePath) ? "(none)" : _settings.MapFilePath;
        _intro.Text = _layers.Count > 0
            ? "Layer mapping rules applied to every import. Right-click or double-click a Read As cell to change a rule.\n" +
              "Changes are saved to the map file."
            : "No user layer map. Choose a map file to apply its rules to every import.\n" +
              "A map file can be created on the Layers page of an import with Save to File.";
    }

    /// <summary>The default settings: the rows are the rules of <paramref name="map"/>.</summary>
    private void FillRuleRows(LayerMap map)
    {
        _base = map;
        _layers = map.Rules.Select(r => new LayerCount(r.Pattern, 0)).ToList();
        _grid.Rows.Clear();
        foreach (LayerCount layer in _layers)
            _grid.Rows.Add(layer.Layer, string.Empty, string.Empty);
        ShowChoices(map);
        ResizeGrid();
        ShowUserMapState();
    }

    /// <summary>No user layer map: nothing is mapped by default.</summary>
    private void ClearFile()
    {
        _settings.MapFilePath = null;
        _fileMap = LayerMap.Empty;
        FillRuleRows(LayerMap.Empty);
        OnChoicesChanged();
    }

    /// <summary>The grid shows up to <see cref="MaxVisibleRows"/> rows, and is hidden when there are none.</summary>
    private void ResizeGrid()
    {
        int visibleRows = Math.Clamp(_layers.Count, 1, MaxVisibleRows);
        _grid.Height = _grid.ColumnHeadersHeight + visibleRows * _grid.RowTemplate.Height + 2;
        _grid.Visible = _layers.Count > 0;
    }

    /// <inheritdoc />
    public string ChecklistTitle => "Layers";

    /// <inheritdoc />
    public int ChecklistOrder => 20;

    /// <summary>Whether the drawing has layers without a Plan2BIM name, which this page can map.</summary>
    public bool HasLayersToMap => _layers.Count > 0;

    /// <summary>Whether the choices differ from those the drawing was read with: the counts of the checklist are then out of date.</summary>
    public bool HasChanges
    {
        // Reads the committed cells only: the checks run while a cell may be edited.
        get
        {
            return !CurrentMap().Rules.Select(r => r.ToString()).SequenceEqual(_base.Rules.Select(r => r.ToString()));
        }
    }

    /// <inheritdoc />
    /// <remarks>
    /// A layer read as a name Plan2BIM does not know blocks the import, and so does a layer of the
    /// drawing nothing was chosen for: it is read as a Plan2BIM layer, or left out with Ignore.
    /// </remarks>
    public ChecklistStatus Check(ImportSettingsContext context)
    {
        List<string> problems = Problems().Select(p => p.Layer).ToList();
        if (problems.Count > 0)
            return ChecklistStatus.Blocking($"Unknown Plan2BIM layer: {List(problems)}.");

        List<string> undecided = _drawingLoaded
            ? _grid.Rows.Cast<DataGridViewRow>().Where(r => TargetOf(r) is null).Select(LayerOf).ToList()
            : new List<string>();
        if (undecided.Count > 0)
            return ChecklistStatus.Blocking(
                $"{(undecided.Count == 1 ? "1 layer is" : $"{undecided.Count} layers are")} not mapped: {List(undecided)}. Assign a Plan2BIM layer or choose Ignore.",
                undecided.Count == 1 ? "1 unmapped layer" : $"{undecided.Count} unmapped layers");
        if (_layers.Count == 0)
            return ChecklistStatus.Ready("All layers use Plan2BIM names.");
        return ChecklistStatus.Ready($"{_layers.Count} layer{(_layers.Count == 1 ? string.Empty : "s")} without Plan2BIM names: {Detail}.");
    }

    /// <summary>The map with the choices of the grid.</summary>
    private LayerMap CurrentMap() =>
        _base.WithChoices(_grid.Rows.Cast<DataGridViewRow>().Select(r => (LayerOf(r), TargetOf(r))));

    /// <summary>Up to five names, then an ellipsis.</summary>
    private static string List(IReadOnlyList<string> names) =>
        string.Join(", ", names.Take(5)) + (names.Count > 5 ? ", ..." : string.Empty);

    /// <summary>
    /// The menu of a Read as cell: Ignore, then the usual Plan2BIM layers grouped by kind, and
    /// Type another... to write a name in the cell. A choice is stored in the cell at once.
    /// </summary>
    private void ShowTargetMenu(int rowIndex, Point location)
    {
        _grid.EndEdit();
        DataGridViewCell cell = _grid.Rows[rowIndex].Cells[TargetColumn];
        void Choose(string value) => cell.Value = value;

        _targetMenu.Items.Clear();
        _targetMenu.Items.Add(new ToolStripMenuItem(NotRead, null, (_, _) => Choose(NotRead)));
        _targetMenu.Items.Add(new ToolStripSeparator());
        foreach (IGrouping<string, string> group in LayerTargets.Suggestions.GroupBy(GroupOf))
        {
            if (group.Count() == 1)
            {
                string only = group.First();
                _targetMenu.Items.Add(new ToolStripMenuItem(only, null, (_, _) => Choose(only)));
                continue;
            }

            var parent = new ToolStripMenuItem(group.Key);
            foreach (string target in group)
                parent.DropDownItems.Add(new ToolStripMenuItem(target, null, (_, _) => Choose(target)));
            _targetMenu.Items.Add(parent);
        }

        _targetMenu.Items.Add(new ToolStripSeparator());
        _targetMenu.Items.Add(new ToolStripMenuItem("Enter Another...", null, (_, _) =>
        {
            _grid.CurrentCell = cell;
            _grid.BeginEdit(true);
        }));
        _targetMenu.Show(_grid, location);
    }

    /// <summary>Menu group of a suggested layer: walls, floors (structural or finish), or the layer itself.</summary>
    private static string GroupOf(string target) =>
        target.StartsWith("WALL-", StringComparison.OrdinalIgnoreCase) ? "Walls"
        : target.StartsWith("FLOOR-STRUCTURAL-", StringComparison.OrdinalIgnoreCase) ? "Slabs"
        : target.StartsWith("FLOOR-FINISH-", StringComparison.OrdinalIgnoreCase) ? "Floor finishes"
        : target;

    /// <summary>Every layer nothing was chosen for is left out on purpose.</summary>
    private void NotReadTheRest()
    {
        _grid.EndEdit();
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (TargetOf(row) is null)
                row.Cells[TargetColumn].Value = NotRead;
        }

        OnChoicesChanged();
    }

    /// <summary>Sets every row to what a map reads its layer as.</summary>
    private void ShowChoices(LayerMap map)
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            row.Cells[TargetColumn].Value = CurrentTarget(map, LayerOf(row)) switch
            {
                null => string.Empty,
                LayerMapRule.NotReadTarget => NotRead,
                string target => target
            };
        }
    }

    /// <summary>
    /// An empty Read as cell shows what to do, in red while a drawing is loaded (as the door and
    /// window types do for codes without a type).
    /// </summary>
    private void OnCellPainting(object? sender, DataGridViewCellPaintingEventArgs e)
    {
        if (e.ColumnIndex != TargetColumn || e.RowIndex < 0 || e.Graphics is null)
            return;

        DataGridViewRow row = _grid.Rows[e.RowIndex];
        bool editing = _grid.IsCurrentCellInEditMode && _grid.CurrentCell == row.Cells[TargetColumn];
        if (editing || TargetOf(row) is not null)
            return;

        e.Paint(e.CellBounds, DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
        TextRenderer.DrawText(e.Graphics, "(not mapped: right-click to assign)", e.CellStyle?.Font ?? _grid.Font, e.CellBounds,
            _drawingLoaded ? SettingsTheme.Danger : SystemColors.GrayText,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.EndEllipsis);
        e.Handled = true;
    }

    /// <summary>A choice changed: show problems and tell the dialog.</summary>
    private void OnChoicesChanged()
    {
        ShowProblems();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Ignore in grey, names Plan2BIM does not know in red with the reason as tooltip; an empty
    /// cell shows its hint (<see cref="OnCellPainting"/>).
    /// </summary>
    private void ShowProblems()
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            DataGridViewCell cell = row.Cells[TargetColumn];
            string? target = TargetOf(row);
            string? problem = target is null ? null : LayerTargets.Problem(target);
            bool undecided = target is null && _drawingLoaded;
            cell.Style.ForeColor = undecided || problem is not null ? SettingsTheme.Danger
                : target == LayerMapRule.NotReadTarget ? SettingsTheme.MutedText
                : SettingsTheme.Text;
            cell.ToolTipText = undecided ? "Assign a Plan2BIM layer, or choose Ignore." : problem ?? string.Empty;
        }
    }

    /// <summary>Rows read as a name Plan2BIM does not know.</summary>
    private IEnumerable<(string Layer, string Problem)> Problems() =>
        _grid.Rows.Cast<DataGridViewRow>()
            .Select(r => (Layer: LayerOf(r), Target: TargetOf(r)))
            .Where(r => r.Target is not null)
            .Select(r => (r.Layer, Problem: LayerTargets.Problem(r.Target)))
            .Where(r => r.Problem is not null)
            .Select(r => (r.Layer, r.Problem!));

    /// <summary>Loads choices from a file: they replace the choices of the grid.</summary>
    private void LoadFromFile()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Load Layer Map",
            Filter = "Layer map files (*.txt;*.csv)|*.txt;*.csv|All files (*.*)|*.*",
            CheckFileExists = true,
            FileName = _settings.MapFilePath ?? ImportSettings.SettingsFile(UserMapFileName)
        };
        if (dialog.ShowDialog(_grid.FindForm()) != DialogResult.OK)
            return;

        try
        {
            LayerMap map = LayerMapFile.Read(dialog.FileName, out IReadOnlyList<string> errors);
            _settings.MapFilePath = dialog.FileName;
            if (_drawingLoaded)
            {
                _base = map;
                ShowChoices(map);
            }
            else
            {
                _fileMap = map;
                FillRuleRows(map);
            }

            OnChoicesChanged();

            if (errors.Count > 0)
                MessageBox.Show(_grid.FindForm(), "Some lines were skipped:\n" + string.Join("\n", errors.Take(10)),
                    ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(_grid.FindForm(), $"The file could not be read:\n{ex.Message}", ProductInfo.Name,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>Saves the choices of the grid, with the earlier choices for other drawings, to a file.</summary>
    private void SaveToFile()
    {
        _grid.EndEdit();
        List<(string Layer, string Problem)> problems = Problems().ToList();
        if (problems.Count > 0)
        {
            MessageBox.Show(_grid.FindForm(), "Correct these layers first:\n" + string.Join("\n", problems.Take(10).Select(p => $"{p.Layer}: {p.Problem}")),
                ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        using var dialog = new SaveFileDialog
        {
            Title = "Save Layer Map",
            Filter = "Layer map files (*.txt)|*.txt|CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            FileName = _settings.MapFilePath ?? ImportSettings.SettingsFile("LayerMap.txt")
        };
        if (dialog.ShowDialog(_grid.FindForm()) != DialogResult.OK)
            return;

        try
        {
            LayerMap map = CurrentMap();
            LayerMapFile.Write(dialog.FileName, map);
            _settings.MapFilePath = dialog.FileName;
            if (!_drawingLoaded)
            {
                _fileMap = map;
                ShowUserMapState();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(_grid.FindForm(), $"The file could not be saved:\n{ex.Message}", ProductInfo.Name,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>What a map reads a layer as (<see cref="LayerMapRule.NotReadTarget"/> when left out); <c>null</c> when no rule reads it.</summary>
    private static string? CurrentTarget(LayerMap map, string layer) =>
        map.TryMap(layer, out string? target, out _) ? target : null;

    private static string LayerOf(DataGridViewRow row) => row.Cells[LayerColumn].Value?.ToString() ?? string.Empty;

    /// <summary>
    /// The Plan2BIM layer chosen for a row: <see cref="LayerMapRule.NotReadTarget"/> for Ignore,
    /// <c>null</c> when nothing was chosen.
    /// </summary>
    private static string? TargetOf(DataGridViewRow row)
    {
        string value = row.Cells[TargetColumn].Value?.ToString()?.Trim() ?? string.Empty;
        return value.Length == 0 ? null : value == NotRead ? LayerMapRule.NotReadTarget : value;
    }
}
