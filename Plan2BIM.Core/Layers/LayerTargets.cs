using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Floors;

namespace Plan2BIM.Core.Layers;

/// <summary>
/// The Plan2BIM layers a layer of the user's drawing can be read as: the usual ones offered in a
/// list, and whether a name the user typed is one Plan2BIM reads.
/// </summary>
public static class LayerTargets
{
    private static readonly FloorLayerRule FloorRule = new();

    /// <summary>Floor layers without a thickness: zones, fills, slopes, ramps and level marks (see <see cref="FloorReader"/>).</summary>
    private static readonly string[] OtherFloorLayers = { "FLOOR-ZONE", "FLOOR-FILL", "FLOOR-SLOPE", "FLOOR-RAMP", "FLOOR-LEVEL" };

    /// <summary>The usual Plan2BIM layers, offered first.</summary>
    public static IReadOnlyList<string> Suggestions { get; } = new[]
    {
        "WALL-10", "WALL-12.5", "WALL-15", "WALL-20", "WALL-25", "WALL-30",
        "COLUMN",
        "FLOOR-STRUCTURAL-15", "FLOOR-STRUCTURAL-20", "FLOOR-STRUCTURAL-25",
        "FLOOR-FINISH-CERAMIC-1", "FLOOR-FINISH-PARQUET-1.5",
        LayerRules.RoomSeparationLayer
    };

    /// <summary>Why a name is not a Plan2BIM layer the import reads; <c>null</c> when it is.</summary>
    /// <param name="target">Layer name typed or chosen by the user.</param>
    public static string? Problem(string? target)
    {
        string name = target?.Trim() ?? string.Empty;
        if (name.Length == 0)
            return "No Plan2BIM layer is given.";
        if (name == LayerMapRule.NotReadTarget)
            return null;

        LayerRules rules = LayerRules.Default;
        if (rules.Walls.IsWallLayer(name))
            return rules.Walls.TryGetThicknessMm(name, out _)
                ? null
                : $"'{name}' needs a thickness in cm, for example WALL-20 or WALL-12.5.";
        if (FloorRule.IsFloorLayer(name))
            return FloorRule.TryParse(name, out _) || OtherFloorLayers.Any(f =>
                    name.Equals(f, StringComparison.OrdinalIgnoreCase) || name.StartsWith(f + "-", StringComparison.OrdinalIgnoreCase))
                ? null
                : $"'{name}' needs a kind and a thickness in cm, for example FLOOR-STRUCTURAL-20 or FLOOR-FINISH-CERAMIC-1.";
        if (rules.IsRead(name))
            return null;

        return $"'{name}' is not a Plan2BIM layer: use WALL-<cm>, COLUMN, FLOOR-STRUCTURAL-<cm>, FLOOR-FINISH-<code>-<cm> or {LayerRules.RoomSeparationLayer}.";
    }
}
