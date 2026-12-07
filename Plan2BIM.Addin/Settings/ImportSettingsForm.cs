using Autodesk.Revit.DB;
using Plan2BIM.Core.Import;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// Import settings dialog, with one page per kind of element (<see cref="ImportSettingsPage"/>):
/// <i>General</i> (level, existing elements), <i>Walls and columns</i>, <i>Doors, windows and
/// openings</i> and <i>Floors</i>. Every page shows the check boxes of its import categories, then
/// the controls of the settings sections that name it; the dialog only arranges the sections
/// (Composite). On confirmation every section checks its choices (the page of a section that
/// refuses is shown), then the choices are stored in the session <see cref="ImportSettings"/>.
/// </summary>
internal sealed class ImportSettingsForm : PagedSettingsForm
{
    private readonly ImportSettings _settings;
    private readonly ImportSettingsContext _context;
    private readonly IReadOnlyList<IImportSettingsSection> _sections;
    private readonly IReadOnlyList<ImportCategoryChoice> _choices;

    /// <summary>One check box per import category of the modules, by category key.</summary>
    private readonly Dictionary<string, (ImportCategory Category, CheckBox Box)> _categoryBoxes = new(StringComparer.Ordinal);

    private readonly CheckBox _skipExisting = new()
    {
        Text = "Skip elements that already exist in the model\n" +
               "(same kind at the same place on the same level; doors and windows are placed in existing walls)",
        AutoSize = true,
        Margin = new Padding(3, 3, 3, 3)
    };

    /// <summary>Builds the dialog.</summary>
    /// <param name="settings">Session settings: initial state, and where the confirmed choices are stored.</param>
    /// <param name="document">Project document.</param>
    /// <param name="categories">The import categories of the modules, with their counts in the drawing; one check box each.</param>
    /// <param name="moduleSections">The settings sections of the modules, in display order.</param>
    /// <param name="drawingFileName">Name of the drawing being imported; <c>null</c> when the dialog is opened on its own.</param>
    /// <param name="drawingSlabMm">Thickest slab of the drawing in millimetres, the slab above when the model has none; <c>null</c> without slabs.</param>
    /// <param name="preferredBaseLevelName">Base level selected first (the level of a linked drawing); <c>null</c> for the lowest level.</param>
    /// <exception cref="System.ArgumentNullException">An argument other than <paramref name="drawingFileName"/>, <paramref name="drawingSlabMm"/> and <paramref name="preferredBaseLevelName"/> is <c>null</c>.</exception>
    public ImportSettingsForm(
        ImportSettings settings,
        Document document,
        IReadOnlyList<ImportCategoryChoice> categories,
        IReadOnlyList<IImportSettingsSection> moduleSections,
        string? drawingFileName = null,
        double? drawingSlabMm = null,
        string? preferredBaseLevelName = null)
        : base(
            "Import settings",
            drawingFileName is null
                ? "Options for the next imports, kept until Revit is closed."
                : $"Drawing: {drawingFileName}",
            drawingFileName is null ? "Save" : "Import")
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        ArgumentNullException.ThrowIfNull(document);
        _choices = categories ?? throw new ArgumentNullException(nameof(categories));
        ArgumentNullException.ThrowIfNull(moduleSections);

        _context = new ImportSettingsContext(document, drawingFileName is not null, IsIncluded);
        Levels = new LevelSettingsSection(drawingSlabMm, preferredBaseLevelName);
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

        Text = drawingFileName is null ? $"{ProductInfo.Name} - Import Settings" : $"{ProductInfo.Name} - Import Settings - {drawingFileName}";

        SuspendLayout();
        foreach (ImportSettingsPage page in ImportSettingsPage.All)
        {
            List<CheckBox> boxes = BoxesOn(page);
            List<IImportSettingsSection> sections = _sections.Where(s => s.Page == page).ToList();
            if (page != ImportSettingsPage.General && boxes.Count == 0 && sections.Count == 0)
                continue;

            AddPage(page);
            if (boxes.Count > 0)
                SetPageTop(page, CategoryGroup(boxes));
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

        FormClosing += OnFormClosing;
    }

    /// <summary>Page shown when the dialog opens; <c>null</c> for the first page.</summary>
    public ImportSettingsPage? StartPage { get; set; }

    /// <summary>
    /// Whether the dialog was closed to read the drawing again (<see cref="DialogResult.Retry"/>):
    /// the choices are stored as on Import, and the command opens the dialog again.
    /// </summary>
    public bool ReloadRequested => DialogResult == DialogResult.Retry;

    /// <inheritdoc />
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        if (StartPage is not null)
            ShowPage(StartPage);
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

    /// <summary>The check boxes of the categories a page shows, in module order.</summary>
    private List<CheckBox> BoxesOn(ImportSettingsPage page) =>
        _categoryBoxes.Values
            .Where(c => ImportSettingsPage.Of(c.Category) == page)
            .Select(c => c.Box)
            .ToList();

    /// <summary>The "Import" group of a page: the check boxes of its categories.</summary>
    private static GroupBox CategoryGroup(IReadOnlyList<CheckBox> boxes)
    {
        var group = new GroupBox
        {
            Text = "Import",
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
            Text = "Existing elements",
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

    /// <summary>Shows under every page title what it imports, for example <c>Walls 12 · Columns 3</c>.</summary>
    private void UpdatePageDetails()
    {
        foreach (ImportSettingsPage page in ImportSettingsPage.All.Where(HasPage))
        {
            List<ImportCategoryChoice> choices = _choices.Where(c => ImportSettingsPage.Of(c.Category) == page).ToList();
            SetPageDetail(page, choices.Count > 0
                ? Describe(choices)
                : page == ImportSettingsPage.General ? GeneralDetail()
                : string.Empty);
        }
    }

    /// <summary>The detail of the General page: what it holds, and what the layer map does.</summary>
    private string GeneralDetail()
    {
        string? layers = _sections.OfType<LayerSettingsSection>().FirstOrDefault()?.Detail;
        return layers is null or "" or "Nothing to map" ? "Levels, units and layers" : $"Levels, units · layers {layers}";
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

    /// <summary>On confirmation: every section checks its choices, then they are stored in the session settings.</summary>
    private void OnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (DialogResult != DialogResult.OK && !ReloadRequested)
            return;

        if (!Levels.Confirm(this, _context))
        {
            ShowPage(Levels.Page);
            e.Cancel = true;
            return;
        }

        if (!ReloadRequested && _context.DrawingLoaded && IncludedCategoryKeys.Count == 0)
        {
            e.Cancel = true;
            MessageBox.Show(this, "Choose at least one category to import.",
                ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        foreach (IImportSettingsSection section in _sections.Skip(1))
        {
            if (section.Confirm(this, _context))
                continue;

            ShowPage(section.Page);
            e.Cancel = true;
            return;
        }

        foreach (IImportSettingsSection section in _sections)
            section.Save();
        foreach ((ImportCategory category, CheckBox box) in _categoryBoxes.Values)
            _settings.Selection.SetIncluded(category, box.Checked);
        _settings.Selection.SkipExisting = SkipExisting;
    }
}
