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
        "Levels, drawing units and handling of existing elements.");

    /// <summary>Layers: the user's layer names read as Plan2BIM layers.</summary>
    public static ImportSettingsPage Layers { get; } = new(
        "Layers",
        "Map drawing layers that do not use Plan2BIM names. Not needed for drawings on Plan2BIM layers.");

    /// <summary>Walls and columns.</summary>
    public static ImportSettingsPage WallsAndColumns { get; } = new(
        "Walls and Columns",
        "Wall thickness comes from the drawing, wall height from the General page. Choose how columns are created.",
        ImportCategories.Walls, ImportCategories.Columns);

    /// <summary>Doors, windows and empty openings.</summary>
    public static ImportSettingsPage Openings { get; } = new(
        "Openings",
        "Doors, windows and openings are hosted in walls. Each TYPE code needs a Revit type.",
        ImportCategories.Doors, ImportCategories.Windows, ImportCategories.EmptyOpenings);

    /// <summary>Structural slabs and floor finishes.</summary>
    public static ImportSettingsPage Floors { get; } = new(
        "Floors",
        "Slabs and floor finishes are placed on the base level.",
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
