using Plan2BIM.Core.Import;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// A page of the import settings dialog: its title in the navigation, a description, and the
/// import categories whose check boxes it shows. A settings section names the page it belongs to
/// (<see cref="IImportSettingsSection.Page"/>); a category no page lists is shown on
/// <see cref="General"/>.
/// </summary>
internal sealed class ImportSettingsPage
{
    private ImportSettingsPage(string title, string description, params ImportCategory[] categories)
    {
        Title = title;
        Description = description;
        Categories = categories;
    }

    /// <summary>Levels, drawing units and existing elements: shared by every kind of element.</summary>
    public static ImportSettingsPage General { get; } = new(
        "General",
        "The levels the elements are placed on, the units the drawing is read in, and what happens to elements already in the model.");

    /// <summary>Layers: the user's layer names read as Plan2BIM layers.</summary>
    public static ImportSettingsPage Layers { get; } = new(
        "Layers",
        "Layers of the drawing without Plan2BIM names, and what each is read as. A drawing on Plan2BIM layer names needs nothing here.");

    /// <summary>Walls and columns.</summary>
    public static ImportSettingsPage WallsAndColumns { get; } = new(
        "Walls and columns",
        "Walls take their thickness from the drawing and their height from the General page. " +
        "The options below decide how columns are made.",
        ImportCategories.Walls, ImportCategories.Columns);

    /// <summary>Doors, windows and empty openings.</summary>
    public static ImportSettingsPage Openings { get; } = new(
        "Openings",
        "Doors, windows and empty openings are placed in the walls. Every TYPE code of the drawing needs a Revit type.",
        ImportCategories.Doors, ImportCategories.Windows, ImportCategories.EmptyOpenings);

    /// <summary>Structural slabs and floor finishes.</summary>
    public static ImportSettingsPage Floors { get; } = new(
        "Floors",
        "Structural slabs, and finishes with their screed, are placed on the base level of the General page.",
        ImportCategories.Slabs, ImportCategories.FloorFinishes);

    /// <summary>Every page, in navigation order.</summary>
    public static IReadOnlyList<ImportSettingsPage> All { get; } = new[] { General, Layers, WallsAndColumns, Openings, Floors };

    /// <summary>Title shown in the navigation and above the page.</summary>
    public string Title { get; }

    /// <summary>One or two sentences shown under the title.</summary>
    public string Description { get; }

    /// <summary>The import categories whose check boxes the page shows.</summary>
    public IReadOnlyList<ImportCategory> Categories { get; }

    /// <summary>The page that shows the check box of a category: the page listing it, otherwise <see cref="General"/>.</summary>
    /// <param name="category">Import category.</param>
    public static ImportSettingsPage Of(ImportCategory category) =>
        All.FirstOrDefault(p => p.Categories.Any(c => c.Key == category.Key)) ?? General;
}
