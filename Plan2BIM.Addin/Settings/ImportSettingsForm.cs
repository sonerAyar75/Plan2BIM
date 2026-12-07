using Autodesk.Revit.DB;
using Plan2BIM.Core.Import;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// Import settings dialog, with one page per kind of element (<see cref="ImportSettingsPage"/>):
/// <i>General</i> (levels, units, existing elements), <i>Layers</i>, <i>Walls and Columns</i>,
/// <i>Openings</i> and <i>Floors</i>. Every page shows the check boxes of its import categories,
/// then the controls of the settings sections that name it; the dialog only arranges the sections
/// (Composite). On confirmation every section checks its choices (the page of a section that
/// refuses is shown), then the choices are stored in the given <see cref="ImportSettings"/>.
/// </summary>
/// <remarks>
/// Opened without a drawing (the Settings command), the dialog edits the default settings: the
/// sections leave out what belongs to a drawing or a project (levels, the layers of a drawing, the
/// TYPE codes and finish codes). Opened for a drawing, it starts from the session settings, and
/// <i>Save as defaults</i> also writes the choices as the default settings.
/// </remarks>
/// <remarks>
/// Opened for a drawing, the dialog also checks the choices while they are made, like a pilot's
/// checklist: a bar at the top shows the drawing (another link or file can be chosen there, or the
/// drawing reloaded), a page with a warning is amber in the navigation and one with a problem that
/// blocks the import is red, and the list under the pages names each of them with a link to its
/// page. The list stays while a page is open, so a fix shows at once. Import is disabled while a
/// problem blocks; the line beside it says what a warning will leave out.
/// </remarks>
internal sealed class ImportSettingsForm : PagedSettingsForm
{
    /// <summary>How often the checks run while the dialog is open, in milliseconds.</summary>
    private const int CheckInterval = 400;

    private readonly ImportSettings _settings;
    private readonly ImportSettingsContext _context;
    private readonly IReadOnlyList<IImportSettingsSection> _sections;
    private readonly IReadOnlyList<ImportCategoryChoice> _choices;
    private readonly ImportSourceChoice? _source;
    private readonly System.Windows.Forms.Timer _checks = new() { Interval = CheckInterval };
    private string _checksKey = string.Empty;

    /// <summary>One check box per import category of the modules, by category key.</summary>
    private readonly Dictionary<string, (ImportCategory Category, CheckBox Box)> _categoryBoxes = new(StringComparer.Ordinal);

    private readonly CheckBox _skipExisting = new()
    {
        Text = "Skip elements that already exist in the model\n" +
               "Matched by category, location and level; doors and windows are hosted in existing walls.",
        AutoSize = true,
        Margin = new Padding(3, 3, 3, 3)
    };

    private readonly CheckBox _saveAsDefaults = new()
    {
        Text = "Save as defaults",
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        Margin = new Padding(0, 6, 24, 0)
    };

    /// <summary>Builds the dialog.</summary>
    /// <param name="settings">Settings the dialog starts from and stores the confirmed choices in: the session settings for an import, the default settings otherwise.</param>
    /// <param name="document">Project document.</param>
    /// <param name="categories">The import categories of the modules, with their counts in the drawing; one check box each.</param>
    /// <param name="moduleSections">The settings sections of the modules, in display order.</param>
    /// <param name="drawingFileName">Name of the drawing being imported; <c>null</c> when the dialog is opened on its own.</param>
    /// <param name="drawingSlabMm">Thickest slab of the drawing in millimetres, the slab above when the model has none; <c>null</c> without slabs.</param>
    /// <param name="preferredBaseLevelName">Base level selected first (the level of a linked drawing); <c>null</c> for the lowest level.</param>
    /// <param name="source">The drawing and the linked drawings it can be switched to, for the bar at the top; <c>null</c> for no list.</param>
    /// <param name="reloadText">Text of the button of the bar that reads the drawing again (for example <c>Reload link</c>); <c>null</c> for none.</param>
    /// <exception cref="System.ArgumentNullException">An argument other than the optional ones is <c>null</c>.</exception>
    public ImportSettingsForm(
        ImportSettings settings,
        Document document,
        IReadOnlyList<ImportCategoryChoice> categories,
        IReadOnlyList<IImportSettingsSection> moduleSections,
        string? drawingFileName = null,
        double? drawingSlabMm = null,
        string? preferredBaseLevelName = null,
        ImportSourceChoice? source = null,
        string? reloadText = null)
        : base(
            drawingFileName is null ? "Default Settings" : "Import Settings",
            drawingFileName is null
                ? "Applied to every new import. Stored on this computer."
                : "Pages marked amber or red need attention.",
            drawingFileName is null ? "Save" : "Import")
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        ArgumentNullException.ThrowIfNull(document);
        _choices = categories ?? throw new ArgumentNullException(nameof(categories));
        ArgumentNullException.ThrowIfNull(moduleSections);
        _source = source;

        _context = new ImportSettingsContext(document, drawingFileName is not null, IsIncluded);
        Levels = new LevelSettingsSection(settings, drawingSlabMm, preferredBaseLevelName);
        _sections = new IImportSettingsSection[] { Levels }.Concat(moduleSections).ToList();

        foreach (ImportCategoryChoice choice in categories)
        {
            var box = new CheckBox
            {
                AutoSize = true,
                Margin = new Padding(3, 3, 24, 3),
                Text = choice.Count is int n ? $"{choice.Category.Name} ({n})" : choice.Category.Name,
                Checked = settings.Selection.IsIncluded(choice.Category)
            };
            box.CheckedChanged += (_, _) => OnCategoriesChanged();
            _categoryBoxes[choice.Category.Key] = (choice.Category, box);
        }

        _skipExisting.Checked = settings.Selection.SkipExisting;

        Text = drawingFileName is null ? $"{ProductInfo.Name} - Default Settings" : $"{ProductInfo.Name} - Import - {drawingFileName}";

        SuspendLayout();
        if (drawingFileName is not null)
        {
            SetHeader(DrawingBar(drawingFileName, reloadText));
            ShowProblemList();
            new ToolTip().SetToolTip(_saveAsDefaults, "Use these choices as the default settings of every new import.");
            AddFooterOption(_saveAsDefaults);
        }

        foreach (ImportSettingsPage page in ImportSettingsPage.All)
        {
            List<CheckBox> boxes = BoxesOn(page);
            List<IImportSettingsSection> sections = _sections.Where(s => s.Page == page).ToList();
            if (page != ImportSettingsPage.General && boxes.Count == 0 && sections.Count == 0)
                continue;

            AddPage(page);
            if (boxes.Count > 0)
                SetPageTop(page, CategoryGroup(boxes, drawingFileName is null ? "Checked by Default" : "Import"));
            foreach (IImportSettingsSection section in sections)
            {
                foreach (System.Windows.Forms.Control control in section.CreateControls(_context))
                    AddToPage(page, control);
            }

            if (page == ImportSettingsPage.General)
                AddToPage(page, ExistingElementsGroup());
        }

        foreach (LayerSettingsSection layers in _sections.OfType<LayerSettingsSection>())
        {
            layers.Changed += (_, _) => UpdatePageDetails();
            // Closing with Retry stores the choices like Import, and the command reads the drawing again.
            layers.ReloadRequested += (_, _) => DialogResult = DialogResult.Retry;
        }

        UpdatePageDetails();
        ResumeLayout();

        // The checks follow every change on every page (lists, tables, check boxes): they are
        // cheap, so they run on a timer instead of on the events of each control.
        if (_context.DrawingLoaded)
            _checks.Tick += (_, _) => UpdateChecks();

        FormClosing += OnFormClosing;
    }

    /// <summary>Page shown when the dialog opens; <c>null</c> for the first page.</summary>
    public ImportSettingsPage? StartPage { get; set; }

    /// <summary>
    /// Whether the dialog was closed to read the drawing again (<see cref="DialogResult.Retry"/>):
    /// the choices are stored as on Import, and the command opens the dialog again.
    /// </summary>
    public bool ReloadRequested => DialogResult == DialogResult.Retry;

    /// <summary>
    /// The drawing chosen instead of the current one in the bar at the top; set when the dialog was
    /// closed with <see cref="DialogResult.Retry"/> to read it. <c>null</c> to keep the drawing.
    /// </summary>
    public ImportSource? NewSource { get; private set; }

    /// <summary>The page shown when the dialog was closed, to open it there again after a reload.</summary>
    public ImportSettingsPage? LastPage { get; private set; }

    /// <inheritdoc />
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (StartPage is not null)
            ShowPage(StartPage);
        if (_context.DrawingLoaded)
        {
            UpdateChecks();
            _checks.Start();
        }
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _checks.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>The level section: base level, top constraint and unconnected height.</summary>
    public LevelSettingsSection Levels { get; }

    /// <summary>Keys of the categories chosen for import.</summary>
    public IReadOnlyList<string> IncludedCategoryKeys =>
        _categoryBoxes.Values.Where(c => c.Box.Checked).Select(c => c.Category.Key).ToList();

    /// <summary>Whether elements already in the model are skipped.</summary>
    public bool SkipExisting => _skipExisting.Checked;

    /// <summary>Whether a category is chosen for import; <c>false</c> when the dialog does not offer it.</summary>
    /// <param name="category">Import category.</param>
    public bool IsIncluded(ImportCategory category) =>
        _categoryBoxes.TryGetValue(category.Key, out var entry) && entry.Box.Checked;

    /// <summary>
    /// The bar at the top: the drawing being imported, as a list of the linked drawings that can be
    /// imported (and the current file), a button that picks a file on disk, and the reload button.
    /// Choosing another drawing or reloading closes the dialog with <see cref="DialogResult.Retry"/>
    /// so the command reads the drawing; the choices are kept.
    /// </summary>
    private System.Windows.Forms.Control DrawingBar(string drawingFileName, string? reloadText)
    {
        var bar = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        bar.Controls.Add(new Label
        {
            Text = "Drawing",
            Font = SettingsTheme.BodyStrong,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(0, 7, 12, 0)
        });

        if (_source is null)
        {
            bar.Controls.Add(new Label { Text = drawingFileName, AutoSize = true, Margin = new Padding(0, 7, 0, 0) });
        }
        else
        {
            List<ImportSource> options = _source.Links.ToList();
            if (!options.Any(o => o.IsSame(_source.Current)))
                options.Insert(0, _source.Current);

            var list = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = LogicalToDeviceUnits(460), Margin = new Padding(0, 3, 0, 0) };
            list.Items.AddRange(options.Cast<object>().ToArray());
            list.SelectedIndex = options.FindIndex(o => o.IsSame(_source.Current));
            list.SelectionChangeCommitted += (_, _) =>
            {
                if (list.SelectedItem is ImportSource chosen && !chosen.IsSame(_source.Current))
                    Switch(chosen);
            };
            bar.Controls.Add(list);

            var browse = new Button { Text = "...", Margin = new Padding(6, 3, 0, 0) };
            SettingsTheme.StyleSecondary(browse);
            FitHeight(browse, list.Height, LogicalToDeviceUnits(36));
            new ToolTip().SetToolTip(browse, "Select a DXF or DWG file");
            browse.Click += (_, _) =>
            {
                using var dialog = new OpenFileDialog
                {
                    Title = "Select DXF or DWG file",
                    Filter = "DXF or DWG files (*.dxf;*.dwg)|*.dxf;*.dwg|DXF files (*.dxf)|*.dxf|DWG files (*.dwg)|*.dwg|All files (*.*)|*.*",
                    CheckFileExists = true
                };
                if (dialog.ShowDialog(this) == DialogResult.OK)
                    Switch(ImportSource.FromFile(dialog.FileName));
            };
            bar.Controls.Add(browse);
        }

        if (reloadText is not null)
        {
            var reload = new Button { Text = reloadText, Margin = new Padding(12, 3, 0, 0) };
            SettingsTheme.StyleSecondary(reload);
            int height = bar.Controls.OfType<ComboBox>().FirstOrDefault()?.Height ?? reload.PreferredSize.Height;
            FitHeight(reload, height, TextRenderer.MeasureText(reloadText, reload.Font).Width + LogicalToDeviceUnits(24));
            new ToolTip().SetToolTip(reload, "After saving changes to the drawing, click Reload to read it again.");
            reload.Click += (_, _) => DialogResult = DialogResult.Retry;
            bar.Controls.Add(reload);
        }

        // The list takes its height from the font and the screen scaling: the buttons follow it.
        bar.Layout += (_, _) =>
        {
            if (bar.Controls.OfType<ComboBox>().FirstOrDefault() is not ComboBox combo)
                return;
            foreach (Button button in bar.Controls.OfType<Button>().Where(b => b.Height != combo.Height))
                button.Height = combo.Height;
        };

        return bar;
    }

    /// <summary>Makes a button of the drawing bar exactly as high as the drawing list beside it.</summary>
    private static void FitHeight(Button button, int height, int width)
    {
        button.AutoSize = false;
        button.Padding = Padding.Empty;
        button.MinimumSize = System.Drawing.Size.Empty;
        button.Size = new System.Drawing.Size(width, height);
    }

    /// <summary>Closes the dialog to read another drawing; the choices are kept as on a reload.</summary>
    private void Switch(ImportSource source)
    {
        NewSource = source;
        DialogResult = DialogResult.Retry;
    }

    /// <summary>
    /// Runs the checks and shows them: the colour of every page in the navigation, the list under the
    /// pages, the line beside the buttons, and Import, disabled while a problem blocks. Nothing is
    /// redrawn when the results did not change.
    /// </summary>
    private void UpdateChecks()
    {
        List<(ImportSettingsPage Page, ChecklistStatus Status)> found = Checks()
            .Where(c => HasPage(c.Page))
            .OrderByDescending(c => c.Status.State)
            .ToList();
        string key = string.Join("\n", found.Select(f => $"{f.Page.Title}|{f.Status}"));
        if (key == _checksKey)
            return;
        _checksKey = key;

        foreach (ImportSettingsPage page in ImportSettingsPage.All.Where(HasPage))
        {
            ChecklistState state = found.Where(f => f.Page == page).Select(f => f.Status.State).DefaultIfEmpty(ChecklistState.Ready).Max();
            SetPageState(page, state);
        }

        UpdatePageDetails();
        SetWarnings(found.Select(f => (f.Status.State, f.Status.Text, f.Page)).ToList());

        int blocking = found.Count(f => f.Status.State == ChecklistState.Blocking);
        List<ChecklistStatus> warnings = found.Where(f => f.Status.State == ChecklistState.Warning).Select(f => f.Status).ToList();
        AcceptButtonControl.Enabled = blocking == 0;
        AcceptButtonControl.BackColor = blocking == 0 ? SettingsTheme.Accent : System.Drawing.Color.FromArgb(199, 205, 212);

        if (blocking > 0)
        {
            string text = blocking == 1 ? "1 problem must be fixed before import." : $"{blocking} problems must be fixed before import.";
            if (warnings.Count > 0)
                text += warnings.Count == 1 ? " · 1 warning" : $" · {warnings.Count} warnings";
            SetFooterMessage(text, SettingsTheme.Danger);
        }
        else if (warnings.Count > 0)
        {
            string list = string.Join("; ", warnings.Select(w => w.Summary ?? w.Text).Distinct());
            SetFooterMessage(warnings.Count == 1 ? $"Ready, with 1 warning: {list}." : $"Ready, with {warnings.Count} warnings: {list}.", SettingsTheme.Warning);
        }
        else
        {
            SetFooterMessage("Ready to import.", SettingsTheme.MutedText);
        }
    }

    /// <summary>
    /// The warnings and problems of the current choices, each with the page that fixes it: an empty
    /// drawing, the sections with checks of their own (units, levels, layers), and every category
    /// chosen for import (what the sections and the drawing analysis say about it).
    /// </summary>
    private IEnumerable<(ImportSettingsPage Page, ChecklistStatus Status)> Checks()
    {
        LayerSettingsSection? layers = _sections.OfType<LayerSettingsSection>().FirstOrDefault();
        bool empty = _choices.All(c => (c.Count ?? 0) == 0);

        if (empty && layers?.HasLayersToMap != true)
            yield return (ImportSettingsPage.General, ChecklistStatus.Blocking(
                "Nothing to import: no walls, columns, doors, windows or floors were found on Plan2BIM layers. Select another drawing."));

        foreach (IChecklistItem item in _sections.OfType<IChecklistItem>().OrderBy(i => i.ChecklistOrder))
        {
            ChecklistStatus status = item == layers ? LayerStatus(layers, empty) : item.Check(_context);
            if (status.State != ChecklistState.Ready)
                yield return (((IImportSettingsSection)item).Page, status);
        }

        foreach (ImportCategoryChoice choice in _choices)
        {
            if (CategoryStatus(choice) is ChecklistStatus status)
                yield return (ImportSettingsPage.Of(choice.Category), status with { Text = $"{choice.Category.Name}: {status.Text}" });
        }
    }

    /// <summary>
    /// The layers: as the section tells, but an empty drawing on layers without Plan2BIM names blocks
    /// until they are mapped, and changed choices are read when the drawing is read again.
    /// </summary>
    private ChecklistStatus LayerStatus(LayerSettingsSection layers, bool empty)
    {
        ChecklistStatus status = layers.Check(_context);
        if (status.State != ChecklistState.Ready)
            return status;
        if (layers.HasChanges)
            return ChecklistStatus.Warning(
                "Layer mapping changed. Element counts update on Reload or Import.",
                "Layer mapping changed");
        if (empty && layers.HasLayersToMap)
            return ChecklistStatus.Blocking("No elements found on Plan2BIM layers. Map the drawing layers on the Layers page.");
        return status;
    }

    /// <summary>
    /// The warning or problem of a category chosen for import, from the sections and the analysis
    /// (the worst state wins); <c>null</c> when it is ready or not imported.
    /// </summary>
    private ChecklistStatus? CategoryStatus(ImportCategoryChoice choice)
    {
        if (!IsIncluded(choice.Category) || (choice.Count ?? 0) == 0)
            return null;

        List<ChecklistStatus> problems = _sections.OfType<ICategoryChecklist>()
            .Select(s => s.StatusOf(choice.Category, _context))
            .Append(choice.Note)
            .OfType<ChecklistStatus>()
            .Where(s => s.State != ChecklistState.Ready)
            .ToList();
        if (problems.Count == 0)
            return null;

        ChecklistState worst = problems.Max(s => s.State);
        return new ChecklistStatus(worst, string.Join(" ", problems.Select(s => s.Text)),
            problems.FirstOrDefault(s => s.State == worst)?.Summary);
    }

    /// <summary>The check boxes of the categories a page shows, in module order.</summary>
    private List<CheckBox> BoxesOn(ImportSettingsPage page) =>
        _categoryBoxes.Values
            .Where(c => ImportSettingsPage.Of(c.Category) == page)
            .Select(c => c.Box)
            .ToList();

    /// <summary>The "Import" group of a page: the check boxes of its categories.</summary>
    /// <param name="boxes">The check boxes.</param>
    /// <param name="title">Title of the group.</param>
    private static GroupBox CategoryGroup(IReadOnlyList<CheckBox> boxes, string title)
    {
        var group = new GroupBox
        {
            Text = title,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10)
        };
        var layout = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.LeftToRight,
            AutoSize = true,
            Dock = DockStyle.Fill,
            WrapContents = false
        };
        layout.Controls.AddRange(boxes.Cast<System.Windows.Forms.Control>().ToArray());
        group.Controls.Add(layout);
        return group;
    }

    /// <summary>The "Existing elements" group of the General page: the skip option.</summary>
    private GroupBox ExistingElementsGroup()
    {
        var group = new GroupBox
        {
            Text = "Existing Elements",
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10)
        };
        var layout = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false };
        layout.Controls.Add(_skipExisting);
        group.Controls.Add(layout);
        return group;
    }

    /// <summary>The chosen categories changed: the sections update themselves, the navigation shows the new choice.</summary>
    private void OnCategoriesChanged()
    {
        foreach (IImportSettingsSection section in _sections)
            section.Refresh(_context);
        UpdatePageDetails();
    }

    /// <summary>
    /// Shows under every page title what it imports (<c>Walls 12 · Columns 3</c>), or, for a page
    /// with a warning or a problem, the short form of the worst one.
    /// </summary>
    private void UpdatePageDetails()
    {
        foreach (ImportSettingsPage page in ImportSettingsPage.All.Where(HasPage))
        {
            List<ImportCategoryChoice> choices = _choices.Where(c => ImportSettingsPage.Of(c.Category) == page).ToList();
            SetPageDetail(page, ProblemDetail(page) ?? (choices.Count > 0
                ? Describe(choices)
                : page == ImportSettingsPage.General ? "Levels, units and existing elements"
                : _sections.OfType<LayerSettingsSection>().FirstOrDefault(s => s.Page == page)?.Detail ?? string.Empty));
        }
    }

    /// <summary>The short form of the worst warning or problem of a page; <c>null</c> when it has none or no drawing is loaded.</summary>
    private string? ProblemDetail(ImportSettingsPage page)
    {
        if (!_context.DrawingLoaded)
            return null;
        ChecklistStatus? worst = Checks().Where(c => c.Page == page).Select(c => c.Status).OrderByDescending(s => s.State).FirstOrDefault();
        return worst is null ? null : worst.State == ChecklistState.Blocking ? worst.Summary ?? "Must be resolved" : worst.Summary ?? "Review the warning";
    }

    /// <summary>The chosen categories with their counts, or "Not imported".</summary>
    private string Describe(IEnumerable<ImportCategoryChoice> choices)
    {
        List<string> parts = choices
            .Where(c => IsIncluded(c.Category))
            .Select(c => c.Count is int n ? $"{c.Category.Name} {n}" : c.Category.Name)
            .ToList();
        return parts.Count == 0 ? "Not imported" : string.Join(" · ", parts);
    }

    /// <summary>
    /// On confirmation: every section checks its choices, then they are stored in the settings of the
    /// dialog, and with <i>Save as defaults</i> also written as the default settings.
    /// </summary>
    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        LastPage = CurrentPage;
        if (DialogResult != DialogResult.OK && !ReloadRequested)
            return;

        if (!Levels.Confirm(this, _context))
        {
            NewSource = null;
            ShowPage(Levels.Page);
            e.Cancel = true;
            return;
        }

        if (!ReloadRequested && _context.DrawingLoaded && IncludedCategoryKeys.Count == 0)
        {
            e.Cancel = true;
            MessageBox.Show(this, "Select at least one category to import.",
                ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        foreach (IImportSettingsSection section in _sections.Skip(1))
        {
            if (section.Confirm(this, _context))
                continue;

            NewSource = null;
            ShowPage(section.Page);
            e.Cancel = true;
            return;
        }

        _checks.Stop();
        foreach (IImportSettingsSection section in _sections)
            section.Save();
        foreach ((ImportCategory category, CheckBox box) in _categoryBoxes.Values)
            _settings.Selection.SetIncluded(category, box.Checked);
        _settings.Selection.SkipExisting = SkipExisting;

        if (DialogResult == DialogResult.OK && _context.DrawingLoaded && _saveAsDefaults.Checked &&
            _settings.SaveAsDefaults() is string error)
            MessageBox.Show(this, error, ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    }
}
