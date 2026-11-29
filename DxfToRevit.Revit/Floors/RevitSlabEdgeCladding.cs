#if REVIT_API_AVAILABLE
using Autodesk.Revit.DB;
using DxfToRevit.Revit.Common;
using System.Globalization;
using System.IO;

namespace DxfToRevit.Revit.Floors;

/// <summary>
/// Puts the side cladding of a raised floor along the outer top edges of its top finish, as a slab
/// edge hanging down under the top: a rectangular profile family generated per size, and a slab
/// edge type per size and material.
/// </summary>
/// <remarks>
/// The profile is drawn in the profile family's plane with its origin on the floor edge: X across
/// the edge (negative under the floor), Y up. The cladding spans X from −(inset + thickness) to
/// −inset and Y from −(top thickness + height) to −top thickness. The material is the finish
/// material (top layer) of the floor type the finish type map gives for the cladding's code.
/// Should Revit place it on the outer side of the edge, <c>Flip</c> on the slab edge turns it.
/// </remarks>
internal sealed class RevitSlabEdgeCladding
{
    /// <summary>Profile family templates, in order of preference.</summary>
    public static readonly IReadOnlyList<string> TemplateFileNames = new[] { "Metric Profile.rft", "Profile.rft" };

    private readonly Document _document;
    private readonly Dictionary<string, SlabEdgeType> _types = new(StringComparer.OrdinalIgnoreCase);
    private string? _templatePath;
    private bool _templateSearched;

    /// <summary>Creates the cladding writer for a project.</summary>
    /// <param name="document">Project document.</param>
    public RevitSlabEdgeCladding(Document document)
    {
        _document = document ?? throw new ArgumentNullException(nameof(document));
    }

    /// <summary>
    /// The slab edge type of a cladding, with its profile family loaded; built on first use. Call it
    /// before the floor's change scope, as it loads a family.
    /// </summary>
    /// <param name="cladding">The cladding.</param>
    /// <param name="error">Why there is none.</param>
    public SlabEdgeType? Resolve(FloorEdgeCladdingArgs cladding, out string? error)
    {
        error = null;
        string size = $"{Mm(cladding.ThicknessMm)} x {Mm(cladding.HeightMm)} mm";
        string profileName = $"DxfToRevit Cladding {size} at {Mm(Ft2Mm(cladding.TopBelowFloorTopFeet))}-{Mm(Ft2Mm(cladding.InsetFeet))}";
        string typeName = $"Cladding {cladding.Code} {size}";
        string key = $"{typeName}|{profileName}";
        if (_types.TryGetValue(key, out SlabEdgeType? cached) && cached.IsValidObject)
            return cached;

        FamilySymbol? profile = FindProfile(profileName) ?? BuildProfile(profileName, cladding, out error);
        if (profile is null)
            return null;

        SlabEdgeType? template = new FilteredElementCollector(_document).OfClass(typeof(SlabEdgeType)).Cast<SlabEdgeType>().FirstOrDefault();
        if (template is null)
        {
            error = "The project has no slab edge type to make the side cladding from.";
            return null;
        }

        try
        {
            SlabEdgeType? type = new FilteredElementCollector(_document).OfClass(typeof(SlabEdgeType)).Cast<SlabEdgeType>()
                .FirstOrDefault(t => string.Equals(t.Name, typeName, StringComparison.OrdinalIgnoreCase)
                                     && t.get_Parameter(BuiltInParameter.SLAB_EDGE_PROFILE_PARAM)?.AsElementId() == profile.Id);
            if (type is null)
            {
                using var tx = RevitChangeScope.Start(_document, "DxfToRevit Create Slab Edge Type");
                type = (SlabEdgeType)template.Duplicate(UniqueTypeName(typeName));
                if (type.get_Parameter(BuiltInParameter.SLAB_EDGE_PROFILE_PARAM) is not { IsReadOnly: false } profileParam || !profileParam.Set(profile.Id))
                {
                    tx.RollBack();
                    error = "The profile of the side cladding could not be set on its slab edge type.";
                    return null;
                }

                ElementId material = MaterialOf(cladding.TemplateTypeKey);
                if (material != ElementId.InvalidElementId)
                    type.get_Parameter(BuiltInParameter.SLAB_EDGE_MATERIAL_PARAM)?.Set(material);
                tx.Commit();
            }

            return _types[key] = type;
        }
        catch (Exception ex)
        {
            error = $"Could not make the slab edge type of the side cladding: {ex.Message}";
            return null;
        }
    }

    /// <summary>
    /// Puts a slab edge of the type along the outer edges of the floor's top face. Call it inside the
    /// floor's change scope, after the floor is made.
    /// </summary>
    /// <param name="floor">The top finish floor.</param>
    /// <param name="type">Slab edge type (<see cref="Resolve"/>).</param>
    /// <returns>Why the cladding could not be made; <c>null</c> when it was.</returns>
    public string? Add(Floor floor, SlabEdgeType type)
    {
        try
        {
            _document.Regenerate();
            var options = new Options { ComputeReferences = true, IncludeNonVisibleObjects = false };
            PlanarFace? top = floor.get_Geometry(options)
                .OfType<Solid>()
                .Where(s => s.Volume > 0)
                .SelectMany(s => s.Faces.OfType<PlanarFace>())
                .Where(f => f.FaceNormal.Z > 0.99)
                .OrderByDescending(f => f.Area)
                .FirstOrDefault();
            if (top is null)
                return "Side cladding not made: the top face of the floor was not found.";

            EdgeArray outer = top.EdgeLoops.Cast<EdgeArray>()
                .OrderByDescending(loop => loop.Cast<Edge>().Sum(e => e.ApproximateLength))
                .First();
            var references = new ReferenceArray();
            foreach (Edge edge in outer)
                references.Append(edge.Reference);

            _document.Create.NewSlabEdge(type, references);
            return null;
        }
        catch (Exception ex)
        {
            return $"Side cladding not made: {ex.Message}";
        }
    }

    /// <summary>The finish material (top layer) of a floor type given by its key (<c>Family::Type</c> or a type name).</summary>
    private ElementId MaterialOf(string? key)
    {
        if (key is null)
            return ElementId.InvalidElementId;

        string typeName = key;
        int separator = key.IndexOf("::", StringComparison.Ordinal);
        if (separator >= 0)
            typeName = key[(separator + 2)..].Trim();

        FloorType? type = new FilteredElementCollector(_document).OfClass(typeof(FloorType)).Cast<FloorType>()
            .FirstOrDefault(t => string.Equals(t.Name, typeName, StringComparison.OrdinalIgnoreCase));
        IList<CompoundStructureLayer>? layers = type?.GetCompoundStructure()?.GetLayers();
        return layers is { Count: > 0 } ? layers[0].MaterialId : ElementId.InvalidElementId;
    }

    /// <summary>A type name not used by another slab edge type.</summary>
    private string UniqueTypeName(string name)
    {
        var names = new HashSet<string>(
            new FilteredElementCollector(_document).OfClass(typeof(SlabEdgeType)).Select(t => t.Name),
            StringComparer.OrdinalIgnoreCase);
        string candidate = name;
        for (int i = 2; names.Contains(candidate); i++)
            candidate = $"{name} ({i})";
        return candidate;
    }

    /// <summary>The type of a profile family already in the project, or <c>null</c>.</summary>
    private FamilySymbol? FindProfile(string familyName)
    {
        Family? family = new FilteredElementCollector(_document).OfClass(typeof(Family)).Cast<Family>()
            .FirstOrDefault(f => string.Equals(f.Name, familyName, StringComparison.OrdinalIgnoreCase));
        ElementId? id = family?.GetFamilySymbolIds().FirstOrDefault();
        return id is null ? null : _document.GetElement(id) as FamilySymbol;
    }

    /// <summary>Builds the rectangular profile family of the cladding and loads it.</summary>
    private FamilySymbol? BuildProfile(string familyName, FloorEdgeCladdingArgs c, out string? error)
    {
        error = null;
        string? template = FindTemplate();
        if (template is null)
        {
            error = "The profile family template (Metric Profile.rft) was not found; the side cladding was not made.";
            return null;
        }

        Document? family = null;
        string? path = null;
        try
        {
            family = _document.Application.NewFamilyDocument(template);
            View? view = new FilteredElementCollector(family).OfClass(typeof(ViewPlan)).Cast<View>().FirstOrDefault(v => !v.IsTemplate);
            if (view is null)
            {
                error = "The profile family template has no plan view to draw the profile in.";
                return null;
            }

            double x0 = -(c.InsetFeet + c.ThicknessFeet), x1 = -c.InsetFeet;
            double y0 = -(c.TopBelowFloorTopFeet + c.HeightFeet), y1 = -c.TopBelowFloorTopFeet;
            var corners = new[] { new XYZ(x0, y0, 0), new XYZ(x1, y0, 0), new XYZ(x1, y1, 0), new XYZ(x0, y1, 0) };
            using (var tx = new Transaction(family, "DxfToRevit Cladding Profile"))
            {
                tx.Start();
                for (int i = 0; i < corners.Length; i++)
                    family.FamilyCreate.NewDetailCurve(view, Line.CreateBound(corners[i], corners[(i + 1) % corners.Length]));
                tx.Commit();
            }

            string dir = Path.Combine(Path.GetTempPath(), "DxfToRevit", "Families");
            Directory.CreateDirectory(dir);
            path = Path.Combine(dir, familyName + ".rfa");
            family.SaveAs(path, new SaveAsOptions { OverwriteExistingFile = true });
            family.Close(false);
            family = null;

            using (var tx = RevitChangeScope.Start(_document, "DxfToRevit Load Cladding Profile"))
            {
                _document.LoadFamily(path, out Family _);
                tx.Commit();
            }

            FamilySymbol? symbol = FindProfile(familyName);
            if (symbol is null)
                error = $"The cladding profile family '{familyName}' was made but could not be loaded.";
            return symbol;
        }
        catch (Exception ex)
        {
            error = $"The cladding profile family could not be made: {ex.Message}";
            return null;
        }
        finally
        {
            try { family?.Close(false); } catch { /* already closed */ }
            if (path is not null)
            {
                try { File.Delete(path); } catch { /* temporary file */ }
            }
        }
    }

    /// <summary>Finds the profile family template in the Revit template folder or the default folder (once).</summary>
    private string? FindTemplate()
    {
        if (_templateSearched)
            return _templatePath;

        _templateSearched = true;
        var app = _document.Application;
        var roots = new List<string?>();
        try { roots.Add(app.FamilyTemplatePath); } catch { /* not configured: fall back to the default folder */ }
        roots.Add(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Autodesk", $"RVT {app.VersionNumber}", "Family Templates"));
        _templatePath = LibraryFileSearch.FindFirst(roots, TemplateFileNames);
        return _templatePath;
    }

    private static double Ft2Mm(double feet) => LengthUnitConverter.FeetToMm(feet);

    private static string Mm(double value) => Math.Round(value).ToString("0", CultureInfo.InvariantCulture);
}
#endif
