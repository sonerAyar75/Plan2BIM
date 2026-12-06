using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Layers;
using Plan2BIM.Core.Walls;

namespace Plan2BIM.Core.Pipeline;

/// <summary>
/// The layer naming rules of a drawing: which layers hold wall faces and which hold columns, and
/// the user's own layer names read as Plan2BIM layers (<see cref="Map"/>). Passed to the analysis
/// (<see cref="CenterLinePipeline"/>), so another office standard is a different set of rules,
/// not a code change. Doors, windows and openings are recognised by block name through their own
/// data-driven registry (<c>OpeningDefinitionRegistry</c>).
/// </summary>
/// <param name="Walls">Wall layer rule.</param>
/// <param name="Columns">Column layer rule.</param>
public sealed record class LayerRules(WallLayerRule Walls, ColumnLayerRule Columns)
{
    /// <summary>Layer of the lines that separate rooms (read by the floor reader).</summary>
    public const string RoomSeparationLayer = "ROOM-SEPARATION";

    private static readonly FloorLayerRule FloorRule = new();

    /// <summary>The default standard: <c>WALL-&lt;cm&gt;</c> walls, <c>COLUMN</c>, <c>COLUMNS</c> and <c>COLUMN-*</c> columns, no layer map.</summary>
    public static LayerRules Default { get; } = new(new WallLayerRule(), new ColumnLayerRule());

    /// <summary>The user's layer names read as Plan2BIM layers; applied before the readers (<see cref="DrawingLayerMapping"/>).</summary>
    public LayerMap Map { get; init; } = LayerMap.Empty;

    /// <summary>
    /// Whether a layer is one a Plan2BIM reader reads: walls, columns, the <c>FLOOR</c> layers and
    /// room separation lines. Such layers are never renamed by the map.
    /// </summary>
    /// <param name="layerName">Layer name.</param>
    public bool IsRead(string? layerName) =>
        Walls.IsWallLayer(layerName)
        || Columns.IsColumnLayer(layerName)
        || FloorRule.IsFloorLayer(layerName)
        || string.Equals(layerName?.Trim(), RoomSeparationLayer, StringComparison.OrdinalIgnoreCase);
}
