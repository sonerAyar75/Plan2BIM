using Plan2BIM.Core.Import;

namespace Plan2BIM.Addin.Settings;

/// <summary>A category check box of the import settings: the category and how many the drawing contains.</summary>
/// <param name="Category">Import category of a module.</param>
/// <param name="Count">Elements in the drawing; <c>null</c> when no drawing is loaded.</param>
internal sealed record class ImportCategoryChoice(ImportCategory Category, int? Count);
