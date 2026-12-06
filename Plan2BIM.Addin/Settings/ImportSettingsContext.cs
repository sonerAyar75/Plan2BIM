using Autodesk.Revit.DB;
using Plan2BIM.Core.Import;

namespace Plan2BIM.Addin.Settings;

/// <summary>What the sections of the settings dialog share: the document, whether a drawing is loaded, and the chosen categories.</summary>
internal sealed class ImportSettingsContext
{
    private readonly Func<ImportCategory, bool> _isIncluded;

    /// <summary>Creates the context.</summary>
    /// <param name="document">Project document.</param>
    /// <param name="drawingLoaded">Whether the dialog is opened for a drawing (not on its own).</param>
    /// <param name="isIncluded">Whether a category is currently chosen in the dialog.</param>
    public ImportSettingsContext(Document document, bool drawingLoaded, Func<ImportCategory, bool> isIncluded)
    {
        Document = document;
        DrawingLoaded = drawingLoaded;
        _isIncluded = isIncluded;
    }

    /// <summary>Project document.</summary>
    public Document Document { get; }

    /// <summary>Whether the dialog is opened for a drawing (not on its own).</summary>
    public bool DrawingLoaded { get; }

    /// <summary>Whether a category is currently chosen in the dialog.</summary>
    /// <param name="category">Import category.</param>
    public bool IsIncluded(ImportCategory category) => _isIncluded(category);
}
