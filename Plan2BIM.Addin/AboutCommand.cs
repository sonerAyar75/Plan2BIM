using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;

namespace Plan2BIM.Addin;

/// <summary>
/// Ribbon command "About": shows a short description of the add-in.
/// </summary>
[Transaction(TransactionMode.ReadOnly)]
public sealed class AboutCommand : IExternalCommand
{
    /// <summary>Shows the about dialog.</summary>
    /// <param name="commandData">Revit command context.</param>
    /// <param name="message">Unused.</param>
    /// <param name="elements">Unused.</param>
    /// <returns>Always <see cref="Result.Succeeded"/>.</returns>
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        TaskDialog.Show($"About {ProductInfo.Name}",
            $"{ProductInfo.FullName}\nBuilds a Revit model from a DXF or DWG plan.\n\n" +
            "Imports walls, columns, floors, doors, windows and openings from a 2D DXF or DWG drawing into the active Revit project.");
        return Result.Succeeded;
    }
}
