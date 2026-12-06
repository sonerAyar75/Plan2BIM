using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Drawings;

/// <summary>A block definition: entities in block coordinates, inserted by <see cref="DrawingBlockReference"/>s.</summary>
/// <param name="Name">Block name as stored in the drawing (<c>*U12</c> for a stretched dynamic block).</param>
/// <param name="Origin">Base point of the block, in block coordinates.</param>
/// <param name="Entities">Entities of the block, in block coordinates.</param>
public sealed record class DrawingBlock(string Name, Vector2 Origin, IReadOnlyList<DrawingEntity> Entities);
