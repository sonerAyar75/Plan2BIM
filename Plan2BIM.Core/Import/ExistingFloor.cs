using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Import;

/// <summary>A floor already in the model.</summary>
/// <param name="ElementId">Element id in the host application.</param>
/// <param name="LevelName">Level name.</param>
/// <param name="IsStructural">Whether it is a structural floor (a slab).</param>
/// <param name="CentroidMm">Area centroid of its outer outline (millimetres).</param>
/// <param name="AreaMm2">Area enclosed by its outer outline (mm²).</param>
public sealed record class ExistingFloor(string ElementId, string? LevelName, bool IsStructural, Vector2 CentroidMm, double AreaMm2);
