using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Walls;

/// <summary>
/// Creates <see cref="WallModel"/>s from face pairs: the centre line runs midway between the
/// overlapping parts of the two faces, and the thickness is the pair's.
/// </summary>
public sealed class WallModelManager
{
    /// <summary>
    /// Creates a wall from a face pair. The faces are trimmed to their overlapping stretch and the
    /// centre line is placed midway between them.
    /// </summary>
    /// <param name="id">Wall identifier.</param>
    /// <param name="facePair">Parallel face pair.</param>
    /// <returns>The wall model with centre line and trimmed faces.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="facePair"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">The faces do not overlap.</exception>
    public WallModel CreateFromFacePair(string id, WallFacePair facePair)
    {
        ArgumentNullException.ThrowIfNull(facePair);

        if (!SegmentOverlapGeometry.TryCreate(
                facePair.FaceA,
                facePair.FaceB,
                out SegmentOverlapGeometry? geometry) || geometry is null)
        {
            throw new InvalidOperationException(
                $"Wall face pair '{facePair.FaceAHandle}' / " +
                $"'{facePair.FaceBHandle}' does not have a valid overlap.");
        }

        return new WallModel(
            id,
            facePair.SourceLayer,
            facePair.ThicknessMm,
            centerLine: geometry.CenterLine,
            faceA: geometry.FaceAOverlap,
            faceB: geometry.FaceBOverlap);
    }
}
