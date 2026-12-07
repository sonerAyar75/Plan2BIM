using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Plan2BIM.Addin.Settings;
using Plan2BIM.Revit.Common;
using System.Windows.Forms;

namespace Plan2BIM.Addin;

/// <summary>
/// Ribbon command "Settings": the default settings of every import (<c>ImportSettings.LoadDefaults</c>),
/// kept on this computer. Saved, they are written to <c>UserDefaults.json</c> in the
/// <c>Plan2BIM</c> folder of the application data (<c>%APPDATA%</c>), and the next imports of the session start from them. Choices of a drawing or a project (levels, the
/// layers of a drawing, the TYPE codes) are made in the import.
/// </summary>
[Transaction(TransactionMode.Manual)]
public sealed class SettingsCommand : IExternalCommand
{
    /// <summary>Shows the settings dialog.</summary>
    /// <param name="commandData">Revit command context.</param>
    /// <param name="message">Error message shown by Revit when the command fails.</param>
    /// <param name="elements">Unused.</param>
    /// <returns><see cref="Result.Succeeded"/> when the defaults were saved, <see cref="Result.Cancelled"/> when the dialog was cancelled, otherwise <see cref="Result.Failed"/>.</returns>
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        Document? document = commandData.Application.ActiveUIDocument?.Document;
        if (document is null || document.IsFamilyDocument)
        {
            message = "Open a project. Plan2BIM does not run in the Family Editor.";
            return Result.Failed;
        }

        var context = new RevitApiDocumentContext(document);
        ImportSettings settings = ImportSettings.LoadDefaults(out string? readError);
        if (readError is not null)
            MessageBox.Show(readError, ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);

        using var form = new ImportSettingsForm(
            settings, document,
            ImportModuleCatalog.Choices(ImportModuleCatalog.Create(context), drawing: null),
            ImportModuleCatalog.CreateSettingsSections(settings, drawing: null));
        if (form.ShowDialog() != DialogResult.OK)
            return Result.Cancelled;

        if (settings.SaveAsDefaults() is string saveError)
        {
            MessageBox.Show(saveError, ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return Result.Failed;
        }

        // The next imports of this session start from the new defaults.
        ImportSettings.Session.Apply(settings.ToDefaults());
        return Result.Succeeded;
    }
}
