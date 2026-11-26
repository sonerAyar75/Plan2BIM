#if REVIT_API_AVAILABLE
using Autodesk.Revit.DB;
using DxfToRevit.Revit.Common;

namespace DxfToRevit.Revit.Floors;

/// <summary>
/// How far floors reach below their level: a slab whose top is at the level reaches its thickness
/// below it, a screed and finish laid above the level does not reach below it. Used to find the
/// slab of a level and how deep it is.
/// </summary>
internal static class RevitFloorDepth
{
    /// <summary>Depth of a floor below its level, in feet (0 when it lies above the level).</summary>
    /// <param name="floor">Floor.</param>
    public static double BelowLevelFeet(Floor floor)
    {
        ArgumentNullException.ThrowIfNull(floor);
        double thickness = floor.get_Parameter(BuiltInParameter.FLOOR_ATTR_THICKNESS_PARAM)?.AsDouble() ?? 0;
        double offset = floor.get_Parameter(BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM)?.AsDouble() ?? 0;
        return Math.Max(0, thickness - offset);
    }

    /// <summary>Depth of the deepest floor below a level, in millimetres; <c>null</c> when no floor reaches below it.</summary>
    /// <param name="document">Project document.</param>
    /// <param name="levelName">Level name (case-insensitive).</param>
    public static double? DeepestBelowLevelMm(Document document, string levelName)
    {
        ArgumentNullException.ThrowIfNull(document);
        Level? level = new FilteredElementCollector(document)
            .OfClass(typeof(Level))
            .Cast<Level>()
            .FirstOrDefault(l => string.Equals(l.Name, levelName, StringComparison.OrdinalIgnoreCase));
        if (level is null)
            return null;

        double deepest = new FilteredElementCollector(document)
            .OfClass(typeof(Floor))
            .Cast<Floor>()
            .Where(f => f.LevelId == level.Id)
            .Select(BelowLevelFeet)
            .DefaultIfEmpty(0)
            .Max();
        return deepest > 1e-6 ? Math.Round(LengthUnitConverter.FeetToMm(deepest), 1) : null;
    }
}
#endif
