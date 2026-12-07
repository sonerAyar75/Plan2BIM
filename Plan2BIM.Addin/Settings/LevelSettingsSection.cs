using Autodesk.Revit.DB;
using Control = System.Windows.Forms.Control;
using Plan2BIM.Revit.Floors;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// The "Import Level" section: base level, top constraint (a level above the base, or
/// <c>Unconnected</c>), the unconnected height and the slab above, under which walls bound to the
/// top level end. Shared by every module.
/// </summary>
internal sealed class LevelSettingsSection : IImportSettingsSection, IChecklistItem
{
    private readonly ComboBox _baseLevels = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 390 };
    private readonly ComboBox _topLevels = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 390 };

    private readonly LengthBox _unconnectedHeight = new(1, 100000, 3000);

    private readonly ImportSettings? _settings;

    private readonly LengthBox _slabAbove = new(0, 2000, 0);

    private readonly Label _slabSource = new()
    {
        AutoSize = true,
        ForeColor = System.Drawing.SystemColors.GrayText,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(6, 7, 3, 3)
    };

    private readonly List<LevelItem> _availableLevels = new();
    private readonly double? _drawingSlabMm;
    private readonly string? _preferredBaseLevelName;
    private Document? _document;

    /// <summary>Creates the section.</summary>
    /// <param name="settings">Session settings: the unconnected height starts from them and is stored there; <c>null</c> to keep it only in the dialog.</param>
    /// <param name="drawingSlabMm">Thickest slab of the drawing in millimetres, used as the slab above when the model has none there.</param>
    /// <param name="preferredBaseLevelName">Base level selected first, for example the level of a linked drawing; <c>null</c> for the lowest level.</param>
    public LevelSettingsSection(ImportSettings? settings = null, double? drawingSlabMm = null, string? preferredBaseLevelName = null)
    {
        _settings = settings;
        if (settings is not null)
            _unconnectedHeight.ValueMm = settings.UnconnectedHeightMm;
        _drawingSlabMm = drawingSlabMm is > 0 ? drawingSlabMm : null;
        _preferredBaseLevelName = preferredBaseLevelName;
    }

    /// <summary>
    /// Thickness of the slab of the top level in millimetres: walls bound to the top level end
    /// under it. <c>null</c> when the top constraint is Unconnected.
    /// </summary>
    public double? SlabAboveMm => SelectedTopLevelName is null ? null : _slabAbove.ValueMm;

    /// <summary>Selected base level name.</summary>
    public string? SelectedBaseLevelName => (_baseLevels.SelectedItem as LevelItem)?.Name;

    /// <summary>Selected top level name; <c>null</c> means "Unconnected".</summary>
    public string? SelectedTopLevelName => (_topLevels.SelectedItem as LevelItem)?.Name;

    /// <summary>Unconnected height in millimetres (used when no top level is selected).</summary>
    public double UnconnectedHeightMm => _unconnectedHeight.ValueMm;

    /// <inheritdoc />
    public ImportSettingsPage Page => ImportSettingsPage.General;

    /// <inheritdoc />
    public IReadOnlyList<Control> CreateControls(ImportSettingsContext context)
    {
        if (!context.DrawingLoaded)
            return new Control[] { DefaultsGroup(context) };

        var group = new GroupBox
        {
            Text = "Levels",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10),
            Dock = DockStyle.Top
        };

        var layout = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = 4,
            AutoSize = true,
            Dock = DockStyle.Fill,
            AutoSizeMode = AutoSizeMode.GrowAndShrink
        };

        var slabRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        slabRow.Controls.Add(_slabAbove);
        slabRow.Controls.Add(_slabSource);

        layout.Controls.Add(Caption("Base Constraint:"), 0, 0);
        layout.Controls.Add(_baseLevels, 1, 0);
        layout.Controls.Add(Caption("Top Constraint:"), 0, 1);
        layout.Controls.Add(_topLevels, 1, 1);
        layout.Controls.Add(Caption("Unconnected Height:"), 0, 2);
        layout.Controls.Add(_unconnectedHeight, 1, 2);
        layout.Controls.Add(Caption("Slab Above:"), 0, 3);
        layout.Controls.Add(slabRow, 1, 3);
        group.Controls.Add(layout);

        _document = context.Document;
        Units units = context.Document.GetUnits();
        _unconnectedHeight.UseUnits(units);
        _slabAbove.UseUnits(units);
        PopulateLevels(context.Document);

        _baseLevels.SelectedIndexChanged += (_, _) =>
        {
            PopulateTopLevels();
            UpdateEnabledState();
        };
        _topLevels.SelectedIndexChanged += (_, _) => UpdateEnabledState();
        UpdateEnabledState();

        return new Control[] { group };
    }

    /// <inheritdoc />
    public void Refresh(ImportSettingsContext context)
    {
        // The levels apply to every category.
    }

    /// <inheritdoc />
    public bool Confirm(IWin32Window owner, ImportSettingsContext context)
    {
        if (!context.DrawingLoaded || SelectedBaseLevelName is not null)
            return true;

        MessageBox.Show(owner,
            "The project has no levels. Create a level before importing.",
            ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    /// <inheritdoc />
    /// <remarks>The levels are chosen for each import and not remembered; the unconnected height is.</remarks>
    public void Save()
    {
        if (_settings is not null)
            _settings.UnconnectedHeightMm = UnconnectedHeightMm;
    }

    /// <inheritdoc />
    public string ChecklistTitle => "Levels";

    /// <inheritdoc />
    public int ChecklistOrder => 30;

    /// <inheritdoc />
    public ChecklistStatus Check(ImportSettingsContext context)
    {
        if (SelectedBaseLevelName is not string baseLevel)
            return ChecklistStatus.Blocking("The project has no levels. Create a level before importing.");
        return SelectedTopLevelName is string top
            ? ChecklistStatus.Ready($"{baseLevel} to {top}")
            : ChecklistStatus.Ready($"{baseLevel}, unconnected height {LengthBox.Format(_document?.GetUnits(), UnconnectedHeightMm)}");
    }

    /// <summary>
    /// The default settings have no levels (they belong to a project): only the unconnected height,
    /// which every import starts from.
    /// </summary>
    private GroupBox DefaultsGroup(ImportSettingsContext context)
    {
        var group = new GroupBox
        {
            Text = "Wall Height",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10),
            Dock = DockStyle.Top
        };
        var layout = new TableLayoutPanel { ColumnCount = 2, RowCount = 2, AutoSize = true, Dock = DockStyle.Fill, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        layout.Controls.Add(Caption("Unconnected Height:"), 0, 0);
        layout.Controls.Add(_unconnectedHeight, 1, 0);
        var note = new Label
        {
            Text = "Used when the top constraint is Unconnected. Levels are selected for each import.",
            AutoSize = true,
            ForeColor = SettingsTheme.MutedText,
            Margin = new Padding(3, 6, 3, 0)
        };
        layout.Controls.Add(note, 0, 1);
        layout.SetColumnSpan(note, 2);
        group.Controls.Add(layout);

        _document = context.Document;
        _unconnectedHeight.UseUnits(context.Document.GetUnits());
        return group;
    }

    /// <summary>A label of the level table.</summary>
    private static Label Caption(string text) =>
        new() { Text = text, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 10, 3) };

    /// <summary>
    /// The height is editable only when Top Constraint is Unconnected, the slab above only with a
    /// top level; the slab above is read from the floors of that level, or else from the drawing.
    /// </summary>
    private void UpdateEnabledState()
    {
        string? top = SelectedTopLevelName;
        _unconnectedHeight.Enabled = top is null;
        _slabAbove.Enabled = top is not null;
        if (top is null)
        {
            _slabSource.Text = "Requires a top constraint";
            return;
        }

        double? fromModel = _document is null ? null : RevitFloorDepth.DeepestBelowLevelMm(_document, top);
        double slabMm = fromModel ?? _drawingSlabMm ?? 0;
        _slabAbove.ValueMm = slabMm;
        _slabSource.Text = fromModel is not null
            ? $"from the floors of {top}; walls are attached to them"
            : _drawingSlabMm is not null ? "from the slabs of this drawing" : "no slab in the model or the drawing";
    }

    /// <summary>Fills the base level list (sorted by elevation) and selects the lowest level.</summary>
    private void PopulateLevels(Document document)
    {
        _baseLevels.Items.Clear();
        _availableLevels.Clear();

        var levels = new FilteredElementCollector(document)
            .OfClass(typeof(Level))
            .Cast<Level>()
            .OrderBy(level => level.Elevation)
            .ThenBy(level => level.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (Level level in levels)
        {
            var item = new LevelItem(level.Name, level.Elevation);
            _baseLevels.Items.Add(item);
            _availableLevels.Add(item);
        }

        if (_baseLevels.Items.Count > 0)
            _baseLevels.SelectedIndex = Math.Max(0, _availableLevels.FindIndex(l => l.Name == _preferredBaseLevelName));

        PopulateTopLevels();
    }

    /// <summary>Fills the top constraint list with "Unconnected" and the levels above the base level, keeping the previous choice.</summary>
    private void PopulateTopLevels()
    {
        string? previousSelection = SelectedTopLevelName;

        _topLevels.Items.Clear();

        // Null selection represents Unconnected.
        _topLevels.Items.Add("Unconnected");

        if (_baseLevels.SelectedItem is LevelItem baseLevel)
        {
            foreach (LevelItem level in _availableLevels)
            {
                if (level.Elevation > baseLevel.Elevation)
                    _topLevels.Items.Add(level);
            }
        }

        _topLevels.SelectedIndex = 0;

        if (!string.IsNullOrWhiteSpace(previousSelection))
        {
            for (int i = 1; i < _topLevels.Items.Count; i++)
            {
                if (_topLevels.Items[i] is LevelItem item &&
                    string.Equals(item.Name, previousSelection, StringComparison.OrdinalIgnoreCase))
                {
                    _topLevels.SelectedIndex = i;
                    break;
                }
            }
        }
    }

    /// <summary>Level entry of the level combo boxes.</summary>
    private sealed record class LevelItem(string Name, double Elevation)
    {
        /// <inheritdoc />
        public override string ToString() => Name;
    }
}
