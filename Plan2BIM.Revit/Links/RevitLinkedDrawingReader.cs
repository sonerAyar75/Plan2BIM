#if REVIT_API_AVAILABLE
using Autodesk.Revit.DB;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Revit.Links;

/// <summary>
/// Finds the DWG and DXF files linked into a project (CAD link instances) with their file path,
/// level and placement, so the import can read the linked file where the link sits.
/// </summary>
/// <remarks>
/// The linked file itself is read, not the geometry Revit shows for the link: Revit's link
/// geometry has lost the block attributes and texts the readers need. Drawings imported into the
/// project (not linked) are listed too, as they cannot be read: Revit keeps no file for them.
/// </remarks>
public static class RevitLinkedDrawingReader
{
    /// <summary>Lists the CAD links of the project that are DWG or DXF files.</summary>
    /// <param name="document">Project document.</param>
    /// <returns>The links, by name.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="document"/> is <c>null</c>.</exception>
    public static IReadOnlyList<LinkedDrawing> Read(Document document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var links = new List<LinkedDrawing>();
        foreach (ImportInstance instance in new FilteredElementCollector(document).OfClass(typeof(ImportInstance)).Cast<ImportInstance>())
        {
            LinkedDrawing? link = Describe(document, instance);
            if (link is not null)
                links.Add(link);
        }

        return links.OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase).ThenBy(l => l.InstanceId).ToList();
    }

    /// <summary>Describes one CAD instance; <c>null</c> when it is not a DWG or DXF.</summary>
    private static LinkedDrawing? Describe(Document document, ImportInstance instance)
    {
        Element? type = document.GetElement(instance.GetTypeId());
        string name = type?.Name ?? instance.Name;
        string? pathProblem = null;
        string? path = instance.IsLinked ? LinkedPath(document, type, out pathProblem) : null;
        string extension = System.IO.Path.GetExtension(path ?? name);
        if (!extension.Equals(".dwg", StringComparison.OrdinalIgnoreCase) && !extension.Equals(".dxf", StringComparison.OrdinalIgnoreCase))
            return null;

        Transform transform = instance.GetTotalTransform();
        LinkedDrawingPlacement.TryCreate(
            (transform.Origin.X, transform.Origin.Y, transform.Origin.Z),
            (transform.BasisX.X, transform.BasisX.Y, transform.BasisX.Z),
            (transform.BasisY.X, transform.BasisY.Y, transform.BasisY.Z),
            (transform.BasisZ.X, transform.BasisZ.Y, transform.BasisZ.Z),
            out PlanTransform? placement,
            out string? placementProblem);

        string? units = type?.get_Parameter(BuiltInParameter.IMPORT_DISPLAY_UNITS)?.AsValueString();
        double? typeScale = type?.get_Parameter(BuiltInParameter.IMPORT_SCALE)?.AsDouble();
        double? instanceScale = instance.get_Parameter(BuiltInParameter.IMPORT_INSTANCE_SCALE)?.AsDouble();

        string? problem = !instance.IsLinked
            ? "Imported, not linked: Revit keeps no file to read. Link the drawing instead."
            : pathProblem ?? placementProblem ?? LinkedDrawingUnits.Problem(typeScale, instanceScale);

        return new LinkedDrawing(
            instance.Id.Value, name, path, LevelName(document, instance), placement, problem,
            new[] { LinkedDrawingUnits.Describe(units, typeScale, instanceScale) })
        {
            ImportUnits = units
        };
    }

    /// <summary>Full path of the linked file, or why it cannot be read.</summary>
    private static string? LinkedPath(Document document, Element? type, out string? problem)
    {
        problem = null;
        if (type is null || !ExternalFileUtils.IsExternalFileReference(document, type.Id))
        {
            problem = "Revit gives no file path for this link.";
            return null;
        }

        ExternalFileReference reference = ExternalFileUtils.GetExternalFileReference(document, type.Id);
        string path = ModelPathUtils.ConvertModelPathToUserVisiblePath(reference.GetAbsolutePath());
        if (!System.IO.File.Exists(path))
            problem = "File not found: " + path;
        return path;
    }

    /// <summary>The link's base level, or the level of the view it belongs to (a link in one view only).</summary>
    private static string? LevelName(Document document, ImportInstance instance)
    {
        ElementId levelId = instance.get_Parameter(BuiltInParameter.IMPORT_BASE_LEVEL)?.AsElementId() ?? ElementId.InvalidElementId;
        if (levelId == ElementId.InvalidElementId && instance.OwnerViewId != ElementId.InvalidElementId)
            levelId = (document.GetElement(instance.OwnerViewId) as View)?.GenLevel?.Id ?? ElementId.InvalidElementId;
        return (document.GetElement(levelId) as Level)?.Name;
    }
}
#endif
