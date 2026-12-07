using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Layers;
using System.Drawing;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// The "Layers" group of the General page: every layer of the drawing that Plan2BIM does not read under its own name,
/// with how many elements it holds and what it is read as (<see cref="LayerMap"/>). A drawing on
/// Plan2BIM layer names has nothing here. The choices are kept for the session and can be loaded
/// from and saved to a file.
/// </summary>
internal sealed class LayerSettingsSection : IImportSettingsSection
{
    /// <summary>The choice of a layer that is not read.</summary>
    private const string NotRead = "(not read)";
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
        EditMode = DataGridViewEditMode.EditOnEnter,
        BackgroundColor = SystemColors.Window,
        RowHeadersVisible = false,
        ScrollBars = ScrollBars.Vertical
    };
    private readonly Label _intro = new() { AutoSize = true, MaximumSize = new Size(560, 0), Margin = new Padding(3, 3, 3, 6) };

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
            int mapped = targets.Count(t => t is not null);
            int notRead = targets.Count - mapped;
            return string.Join(" · ", new[]
            {
                mapped > 0 ? $"{mapped} mapped" : null,
                notRead > 0 ? $"{notRead} not read" : null
            }.Where(p => p is not null));
        }
    }

    /// <inheritdoc />
    public ImportSettingsPage Page => ImportSettingsPage.General;

    /// <inheritdoc />
    public IReadOnlyList<Control> CreateControls(ImportSettingsContext context)
    {
        var target = new DataGridViewComboBoxColumn
        {
            HeaderText = "Read as",
            FillWeight = 45,
            FlatStyle = FlatStyle.Flat,
            DisplayStyle = DataGridViewComboBoxDisplayStyle.DropDownButton
        };
        target.Items.Add(NotRead);
        target.Items.AddRange(LayerTargets.Suggestions.Cast<object>().ToArray());

        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Layer in the drawing", FillWeight = 40, ReadOnly = true });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Elements", FillWeight = 15, ReadOnly = true });
        _grid.Columns.Add(target);
        foreach (LayerCount layer in _layers)
            _grid.Rows.Add(layer.Layer, layer.Count > 0 ? layer.Count.ToString() : string.Empty, NotRead);
        ShowChoices(_base);

        // The list offers the usual layers; any other Plan2BIM layer (WALL-12.5) can be typed.
        _grid.EditingControlShowing += (_, e) =>
        {
            if (e.Control is not ComboBox combo)
                return;
            combo.DropDownStyle = ComboBoxStyle.DropDown;
            combo.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            combo.AutoCompleteSource = AutoCompleteSource.ListItems;
            // A choice from the list counts at once, not when the cell is left. The editing
            // control is reused, so the handler is attached once.
            combo.SelectionChangeCommitted -= OnListChoice;
            combo.SelectionChangeCommitted += OnListChoice;
        };
        _grid.CellValidating += (_, e) =>
        {
            // A typed name becomes an item of the cell, so the cell can hold it.
            if (e.ColumnIndex != TargetColumn || _grid.Rows[e.RowIndex].Cells[e.ColumnIndex] is not DataGridViewComboBoxCell cell)
                return;
            string typed = (e.FormattedValue?.ToString() ?? string.Empty).Trim();
            if (typed.Length > 0 && !cell.Items.Contains(typed))
                cell.Items.Add(typed);
        };
        _grid.DataError += (_, e) => e.ThrowException = false;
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
        fileButtons.Controls.Add(load);
        fileButtons.Controls.Add(save);
        if (_reloadText is not null)
        {
            var reload = new Button { Text = _reloadText, AutoSize = true, Margin = new Padding(24, 3, 3, 3) };
            reload.Click += (_, _) => ReloadRequested?.Invoke(this, EventArgs.Empty);
            fileButtons.Controls.Add(reload);
        }

        _intro.Text = _layers.Count > 0
            ? "These layers do not have Plan2BIM names. Choose what each is read as, or type another\n" +
              "Plan2BIM layer (for example WALL-12.5); layers left as (not read) are not imported."
            : _drawingLoaded
                ? "Every layer of the drawing is read: nothing to map."
                : "Open a drawing to map its layers. Choices saved to a file can be loaded here.";

        var group = new GroupBox
        {
            Text = "Layers",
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

    /// <summary>The map with the choices of the grid.</summary>
    private LayerMap CurrentMap() =>
        _base.WithChoices(_grid.Rows.Cast<DataGridViewRow>().Select(r => (LayerOf(r), TargetOf(r))));

    /// <summary>Sets every row to what a map reads its layer as.</summary>
    private void ShowChoices(LayerMap map)
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            var cell = (DataGridViewComboBoxCell)row.Cells[TargetColumn];
            string value = CurrentTarget(map, LayerOf(row)) ?? NotRead;
            if (!cell.Items.Contains(value))
                cell.Items.Add(value);
            cell.Value = value;
        }
    }

    /// <summary>A Plan2BIM layer was picked from the list: store it at once.</summary>
    private void OnListChoice(object? sender, EventArgs e)
    {
        if (_grid.IsCurrentCellDirty)
            _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
    }

    /// <summary>A choice changed: show problems and tell the dialog.</summary>
    private void OnChoicesChanged()
    {
        ShowProblems();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Not read in grey, names Plan2BIM does not know in red with the reason as tooltip.</summary>
    private void ShowProblems()
    {
        foreach (DataGridViewRow row in _grid.Rows)
        {
            DataGridViewCell cell = row.Cells[TargetColumn];
            string? target = TargetOf(row);
            string? problem = target is null ? null : LayerTargets.Problem(target);
            cell.Style.ForeColor = target is null ? SettingsTheme.MutedText : problem is null ? SettingsTheme.Text : SettingsTheme.Danger;
            cell.ToolTipText = problem ?? string.Empty;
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

    /// <summary>What a map reads a layer as; <c>null</c> when not read.</summary>
    private static string? CurrentTarget(LayerMap map, string layer) =>
        map.TryMap(layer, out string? target, out _) ? target : null;

    private static string LayerOf(DataGridViewRow row) => row.Cells[LayerColumn].Value?.ToString() ?? string.Empty;

    /// <summary>The Plan2BIM layer chosen for a row; <c>null</c> when not read.</summary>
    private static string? TargetOf(DataGridViewRow row)
    {
        string value = row.Cells[TargetColumn].Value?.ToString()?.Trim() ?? string.Empty;
        return value.Length == 0 || value == NotRead ? null : value;
    }
}
