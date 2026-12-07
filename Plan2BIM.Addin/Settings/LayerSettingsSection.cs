using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Layers;
using System.Drawing;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// The Layers page: every layer of the drawing that Plan2BIM does not read under its own name,
/// with how many elements it holds and what it is read as (<see cref="LayerMap"/>). A drawing on
/// Plan2BIM layer names has nothing here. The choices are kept for the session and can be loaded
/// from and saved to a file.
/// </summary>
internal sealed class LayerSettingsSection : IImportSettingsSection, IChecklistItem
{
    /// <summary>The choice of a layer left out on purpose (<see cref="LayerMapRule.NotReadTarget"/>).</summary>
    private const string NotRead = "Don't read";
    private const int LayerColumn = 0;
    private const int CountColumn = 1;
    private const int TargetColumn = 2;
    private const int MaxVisibleRows = 12;

    private readonly LayerImportSettings _settings;
    private readonly IReadOnlyList<LayerCount> _layers;
    private readonly bool _drawingLoaded;
    private readonly string? _reloadText;
    private LayerMap _base;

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
    private readonly Label _intro =new() { AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(3, 3, 3, 6) };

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
                return "Nothing to map";
            List<string?> targets = _grid.Rows.Count == _layers.Count
                ? _grid.Rows.Cast<DataGridViewRow>().Select(TargetOf).ToList()
                : _layers.Select(l => CurrentTarget(_base, l.Layer)).ToList();
            int notRead = targets.Count(t => t == LayerMapRule.NotReadTarget);
            int undecided = targets.Count(t => t is null);
            int mapped = targets.Count - notRead - undecided;
            return string.Join(" · ", new[]
            {
                undecided > 0 && _drawingLoaded ? $"{undecided} to choose" : null,
                mapped > 0 ? $"{mapped} mapped" : null,
                notRead > 0 ? $"{notRead} not read" : null
            }.Where(p => p is not null));
        }
    }

    /// <inheritdoc />
    public ImportSettingsPage Page => ImportSettingsPage.Layers;

    /// <inheritdoc />
    public IReadOnlyList<Control> CreateControls(ImportSettingsContext context)
    {
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Layer in the drawing", FillWeight = 40, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Elements", FillWeight = 15, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Read as", FillWeight = 45 });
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

        int visibleRows = Math.Clamp(_layers.Count, 1, MaxVisibleRows);
        _grid.Height = _grid.ColumnHeadersHeight + visibleRows * _grid.RowTemplate.Height + 2;
        _grid.Visible = _layers.Count > 0;

        var load = new Button { Text = "Load from file...", AutoSize = true };
        var save = new Button { Text = "Save to file...", AutoSize = true };
        load.Click += (_, _) => LoadFromFile();
        save.Click += (_, _) => SaveToFile();
        var fileButtons = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, Margin = new Padding(0, 4, 0, 0) };
        if (_drawingLoaded && _layers.Count > 0)
        {
            var rest = new Button { Text = "Don't read the rest", AutoSize = true, Margin = new Padding(3, 3, 24, 3) };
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
            ? "These layers do not have Plan2BIM names. Right-click (or double-click) a Read as cell to choose\n" +
              "what it is read as, or Don't read to leave the layer out on purpose; another Plan2BIM layer\n" +
              "(for example WALL-12.5) can be typed in the cell."
            : _drawingLoaded
                ? "Every layer of the drawing is read: nothing to map."
                : "Open a drawing to map its layers. Choices saved to a file can be loaded here.";

        var group = new GroupBox
        {
            Text = "Your layer names",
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
                Text = "Changed the drawing? Save it in AutoCAD, then reload: it is read again and these settings open again.",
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

        MessageBox.Show(owner, "Some layers are read as names Plan2BIM does not know:\n" + string.Join("\n", problems.Take(10)),
            ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    /// <inheritdoc />
    public void Save() => _settings.Map = CurrentMap();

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
    /// drawing nothing was chosen for: it is read as a Plan2BIM layer, or left out with Don't read.
    /// </remarks>
    public ChecklistStatus Check(ImportSettingsContext context)
    {
        List<string> problems = Problems().Select(p => p.Layer).ToList();
        if (problems.Count > 0)
            return ChecklistStatus.Blocking($"Read as a name Plan2BIM does not know: {List(problems)}.");

        List<string> undecided = _drawingLoaded
            ? _grid.Rows.Cast<DataGridViewRow>().Where(r => TargetOf(r) is null).Select(LayerOf).ToList()
            : new List<string>();
        if (undecided.Count > 0)
            return ChecklistStatus.Blocking(
                $"{(undecided.Count == 1 ? "1 layer is" : $"{undecided.Count} layers are")} not mapped: {List(undecided)}. Choose what each is read as, or Don't read.",
                undecided.Count == 1 ? "1 layer to map" : $"{undecided.Count} layers to map");
        if (_layers.Count == 0)
            return ChecklistStatus.Ready("Every layer read has a Plan2BIM name.");
        return ChecklistStatus.Ready($"Plan2BIM layer names, and {_layers.Count} other: {Detail}.");
    }

    /// <summary>The map with the choices of the grid.</summary>
    private LayerMap CurrentMap() =>
        _base.WithChoices(_grid.Rows.Cast<DataGridViewRow>().Select(r => (LayerOf(r), TargetOf(r))));

    /// <summary>Up to five names, then an ellipsis.</summary>
    private static string List(IReadOnlyList<string> names) =>
        string.Join(", ", names.Take(5)) + (names.Count > 5 ? ", ..." : string.Empty);

    /// <summary>
    /// The menu of a Read as cell: Don't read, then the usual Plan2BIM layers grouped by kind, and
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
        _targetMenu.Items.Add(new ToolStripMenuItem("Type another...", null, (_, _) =>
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
        TextRenderer.DrawText(e.Graphics, "(not mapped - right-click to choose)", e.CellStyle?.Font ?? _grid.Font, e.CellBounds,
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
    /// Don't read in grey, names Plan2BIM does not know in red with the reason as tooltip; an empty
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
            cell.ToolTipText = undecided ? "Choose what this layer is read as, or Don't read." : problem ?? string.Empty;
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
            Title = "Load layer map",
            Filter = "Layer map files (*.txt;*.csv)|*.txt;*.csv|All files (*.*)|*.*",
            CheckFileExists = true,
            FileName = _settings.MapFilePath ?? string.Empty
        };
        if (dialog.ShowDialog(_grid.FindForm()) != DialogResult.OK)
            return;

        try
        {
            LayerMap map = LayerMapFile.Read(dialog.FileName, out IReadOnlyList<string> errors);
            _base = map;
            _settings.MapFilePath = dialog.FileName;
            ShowChoices(map);
            OnChoicesChanged();

            if (errors.Count > 0)
                MessageBox.Show(_grid.FindForm(), "Some lines were skipped:\n" + string.Join("\n", errors.Take(10)),
                    ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            MessageBox.Show(_grid.FindForm(), $"Could not read the file:\n{ex.Message}", ProductInfo.Name,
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
            Title = "Save layer map",
            Filter = "Layer map files (*.txt)|*.txt|CSV files (*.csv)|*.csv|All files (*.*)|*.*",
            FileName = _settings.MapFilePath ?? "LayerMap.txt"
        };
        if (dialog.ShowDialog(_grid.FindForm()) != DialogResult.OK)
            return;

        try
        {
            LayerMapFile.Write(dialog.FileName, CurrentMap());
            _settings.MapFilePath = dialog.FileName;
        }
        catch (Exception ex)
        {
            MessageBox.Show(_grid.FindForm(), $"Could not save the file:\n{ex.Message}", ProductInfo.Name,
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    /// <summary>What a map reads a layer as (<see cref="LayerMapRule.NotReadTarget"/> when left out); <c>null</c> when no rule reads it.</summary>
    private static string? CurrentTarget(LayerMap map, string layer) =>
        map.TryMap(layer, out string? target, out _) ? target : null;

    private static string LayerOf(DataGridViewRow row) => row.Cells[LayerColumn].Value?.ToString() ?? string.Empty;

    /// <summary>
    /// The Plan2BIM layer chosen for a row: <see cref="LayerMapRule.NotReadTarget"/> for Don't read,
    /// <c>null</c> when nothing was chosen.
    /// </summary>
    private static string? TargetOf(DataGridViewRow row)
    {
        string value = row.Cells[TargetColumn].Value?.ToString()?.Trim() ?? string.Empty;
        return value.Length == 0 ? null : value == NotRead ? LayerMapRule.NotReadTarget : value;
    }
}
