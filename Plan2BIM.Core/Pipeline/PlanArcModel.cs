using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Pipeline;

/// <summary>An arc or circle read from a drawing, in the plan, with its source layer and handle.</summary>
/// <param name="Geometry">The arc (a full circle for a CIRCLE).</param>
/// <param name="LayerName">Source layer name.</param>
/// <param name="Handle">Drawing handle of the entity.</param>
public sealed record class PlanArcModel(Arc2D Geometry, string LayerName, string Handle);
