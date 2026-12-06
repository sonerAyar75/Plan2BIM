#if REVIT_API_AVAILABLE
using Autodesk.Revit.DB;

namespace Plan2BIM.Revit.Links;

/// <summary>
/// Reloads a CAD link from its file, so that the drawing Revit shows matches the file the import
/// reads again after the user changed it.
/// </summary>
public static class RevitLinkedDrawingReloader
{
    /// <summary>Reloads the link type of a CAD link instance.</summary>
    /// <param name="document">Project document.</param>
    /// <param name="instanceId">Id of the CAD link instance (<see cref="LinkedDrawing.InstanceId"/>).</param>
    /// <param name="problem">Why the link could not be reloaded; <c>null</c> when it was.</param>
    /// <returns>Whether Revit reloaded the link.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="document"/> is <c>null</c>.</exception>
    public static bool TryReload(Document document, long instanceId, out string? problem)
    {
        ArgumentNullException.ThrowIfNull(document);
        problem = null;

        if (document.GetElement(new ElementId(instanceId)) is not ImportInstance instance
            || document.GetElement(instance.GetTypeId()) is not CADLinkType type)
        {
            problem = "The link is no longer in the project.";
            return false;
        }

        try
        {
            LinkLoadResult result = Reload(document, type);
            if (LinkLoadResult.IsCodeSuccess(result.LoadResult))
                return true;
            problem = $"Revit could not reload the link: {result.LoadResult}.";
            return false;
        }
        catch (Exception ex)
        {
            problem = $"Revit could not reload the link: {ex.Message}";
            return false;
        }
    }

    /// <summary>Reloads outside a transaction, or inside one when Revit asks for it.</summary>
    private static LinkLoadResult Reload(Document document, CADLinkType type)
    {
        try
        {
            return type.Reload();
        }
        catch (Autodesk.Revit.Exceptions.ModificationOutsideTransactionException)
        {
            using var transaction = new Transaction(document, "Reload linked drawing");
            transaction.Start();
            LinkLoadResult result = type.Reload();
            transaction.Commit();
            return result;
        }
    }
}
#endif
