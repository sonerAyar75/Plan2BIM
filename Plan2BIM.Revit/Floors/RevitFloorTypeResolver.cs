#if REVIT_API_AVAILABLE
using Autodesk.Revit.DB;
using Plan2BIM.Core.Floors;
using Plan2BIM.Revit.Common;

namespace Plan2BIM.Revit.Floors;

/// <summary>
/// Provides the floor type of a request: the type named by <see cref="FloorTypeNaming"/> when the
/// project has it, otherwise a copy of the template type (<see cref="FloorTypeProperties.TemplateTypeKey"/>,
/// or the default floor type) whose layers are replaced by the layers of the request, created in
/// its own change. Results are cached for the lifetime of the resolver.
/// </summary>
/// <remarks>
/// Materials come from the template: a slab takes its structural material; a finish takes the
/// material of its top layer for the finish and of its second layer for the screed (none when the
/// template has one layer). The bottom layer is the core of the new type, the layers above it are
/// the top shell. A type that already has the name is used as it is, so materials changed by the
/// user are kept. A template that the import made itself is not copied: the type it was made from
/// is (see <see cref="FloorTypeNaming.TemplateChain"/>), so repeated imports give the same names.
/// </remarks>
internal sealed class RevitFloorTypeResolver
{
    private readonly Document _document;
    private readonly Dictionary<string, FloorType> _cache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Creates the resolver.</summary>
    /// <param name="document">Project document.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="document"/> is <c>null</c>.</exception>
    public RevitFloorTypeResolver(Document document)
    {
        _document = document ?? throw new ArgumentNullException(nameof(document));
    }

    /// <summary>Returns the floor type for the arguments, making it when needed.</summary>
    /// <param name="args">Floor arguments.</param>
    /// <param name="error">Reason when no type could be provided.</param>
    public FloorType? Resolve(FloorCreateArgs args, out string? error)
    {
        error = null;
        List<FloorType> types = new FilteredElementCollector(_document)
            .OfClass(typeof(FloorType))
            .Cast<FloorType>()
            .Where(t => !t.IsFoundationSlab)
            .OrderBy(t => t.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        FloorType? found = FindTemplate(types, args.Type.TemplateTypeKey, out error);
        if (found is null)
            return null;

        FloorType template = RootTemplate(types, found);

        string name = FloorTypeNaming.Name(args.LayerName, template.Name);
        if (_cache.TryGetValue(name, out FloorType? cached) && cached.IsValidObject)
            return cached;

        FloorType? result = types.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase))
                            ?? Duplicate(template, name, args.Type, out error);
        if (result is not null)
            _cache[name] = result;
        return result;
    }

    /// <summary>
    /// The type a template made by the import was made from, followed down to a type the import did
    /// not make (or to the last one still in the project). Revit makes the type used last the default
    /// floor type, so without this each import would copy the types of the one before and stack the
    /// template names: <c>CARPET 20 mm (LAMINATE 10 mm (Generic 150mm))</c>.
    /// </summary>
    private static FloorType RootTemplate(IReadOnlyList<FloorType> types, FloorType template)
    {
        foreach (string name in FloorTypeNaming.TemplateChain(template.Name))
        {
            FloorType? inner = types.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase));
            if (inner is null)
                break;
            template = inner;
        }

        return template;
    }

    /// <summary>The template type: the type with the key (<c>Type</c> or <c>Family::Type</c>), or the default floor type.</summary>
    private FloorType? FindTemplate(IReadOnlyList<FloorType> types, string? key, out string? error)
    {
        error = null;
        if (key is null)
        {
            ElementId defaultId = _document.GetDefaultElementTypeId(ElementTypeGroup.FloorType);
            FloorType? fallback = _document.GetElement(defaultId) as FloorType ?? types.FirstOrDefault();
            if (fallback is null)
                error = "The project has no floor type.";
            return fallback;
        }

        string typeName = key;
        string? familyName = null;
        int separator = key.IndexOf("::", StringComparison.Ordinal);
        if (separator >= 0)
        {
            familyName = key[..separator].Trim();
            typeName = key[(separator + 2)..].Trim();
        }

        FloorType? found = types.FirstOrDefault(t =>
            string.Equals(t.Name, typeName, StringComparison.OrdinalIgnoreCase) &&
            (familyName is null || string.Equals(t.FamilyName, familyName, StringComparison.OrdinalIgnoreCase)));
        if (found is null)
        {
            string available = string.Join(", ", types.Take(10).Select(t => $"'{t.Name}'"));
            error = $"Floor type '{key}' not found. Available types: {available}.";
        }

        return found;
    }

    /// <summary>Duplicates the template and gives the copy the layers of <paramref name="type"/>.</summary>
    private FloorType? Duplicate(FloorType template, string name, FloorTypeProperties type, out string? error)
    {
        error = null;
        try
        {
            using var tx = RevitChangeScope.Start(_document, "Plan2BIM Create FloorType");

            var newType = (FloorType)template.Duplicate(name);
            CompoundStructure structure = BuildStructure(template.GetCompoundStructure(), type);
            if (!structure.IsValid(_document, out IDictionary<int, CompoundStructureError> errors, out _))
            {
                tx.RollBack();
                error = $"The layers of floor type '{name}' are not valid ({string.Join(", ", errors.Values.Distinct())}).";
                return null;
            }

            newType.SetCompoundStructure(structure);
            tx.Commit();
            return newType;
        }
        catch (Exception ex)
        {
            error = $"Failed to create floor type '{name}': {ex.Message}";
            return null;
        }
    }

    /// <summary>The layers of the request with the materials of the template; the bottom layer is the core.</summary>
    private static CompoundStructure BuildStructure(CompoundStructure? template, FloorTypeProperties type)
    {
        IList<CompoundStructureLayer> source = template?.GetLayers() ?? new List<CompoundStructureLayer>();

        var layers = new List<CompoundStructureLayer>();
        for (int i = 0; i < type.Layers.Count; i++)
        {
            FloorTypeLayer layer = type.Layers[i];
            bool core = i == type.Layers.Count - 1;
            MaterialFunctionAssignment function = core ? MaterialFunctionAssignment.Structure
                : MaterialFunctionAssignment.Finish1;
            layers.Add(new CompoundStructureLayer(
                LengthUnitConverter.MmToFeet(layer.ThicknessMm), function, MaterialOf(template, source, layer.Role)));
        }

        CompoundStructure structure = CompoundStructure.CreateSimpleCompoundStructure(layers);
        // The simple structure is made for walls; floors must have no end wrapping, otherwise
        // Revit reports a wrong end cap and refuses the type.
        structure.EndCap = EndCapCondition.NoEndCap;
        structure.OpeningWrapping = OpeningWrappingCondition.None;
        structure.SetNumberOfShellLayers(ShellLayerType.Exterior, layers.Count - 1);
        structure.SetNumberOfShellLayers(ShellLayerType.Interior, 0);
        structure.StructuralMaterialIndex = layers.Count - 1;
        // A sloped floor (a shower) gets a variable screed: its top follows the shape points, its bottom stays flat.
        int screed = type.Layers.ToList().FindIndex(l => l.Role == FloorTypeLayerRole.Screed);
        if (screed < 0 && type.FillCode is not null)
            screed = type.Layers.Count - 1;   // a fill body sloping on top: the fill itself varies
        if (type.IsSloped && screed >= 0 && structure.CanLayerBeVariable(screed))
            structure.VariableLayerIndex = screed;
        return structure;
    }

    /// <summary>The template material for a layer role.</summary>
    private static ElementId MaterialOf(CompoundStructure? template, IList<CompoundStructureLayer> layers, FloorTypeLayerRole role)
    {
        if (layers.Count == 0)
            return ElementId.InvalidElementId;

        switch (role)
        {
            case FloorTypeLayerRole.Finish:
                return layers[0].MaterialId;

            case FloorTypeLayerRole.Screed:
                return layers.Count > 1 ? layers[1].MaterialId : ElementId.InvalidElementId;

            default:
                int index = template?.StructuralMaterialIndex ?? -1;
                if (index < 0 || index >= layers.Count)
                {
                    index = layers.ToList().FindIndex(l => l.Function == MaterialFunctionAssignment.Structure);
                    if (index < 0)
                        index = layers.Select((l, i) => (l.Width, i)).Max().i;
                }

                return layers[index].MaterialId;
        }
    }
}
#endif
