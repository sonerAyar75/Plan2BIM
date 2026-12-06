using Plan2BIM.Core.Openings;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// Finds the doorways that get a threshold, and the finish of each threshold.
/// </summary>
/// <remarks>
/// A door stands on the finished floor and the wall below it is open down to the slab, as is a
/// passage (an empty opening without a sill), so screed and finish run through the doorway. The
/// threshold takes the finish of the room the leaf opens into (the side of the hinge circle), or
/// of the other side when that room has none, or one fixed finish for all (marble). It is a floor
/// of its own with a type of its own, so its type can be changed in the host later.
/// </remarks>
public sealed class ThresholdPlanner
{
    /// <summary>How far past the wall face the rooms on either side are looked for, in millimetres.</summary>
    public double ProbeMm { get; init; } = 200;

    /// <summary>The doorways of the doors and passages of a drawing.</summary>
    /// <param name="openings">Openings of the analysis.</param>
    /// <param name="doors">Whether doors are imported.</param>
    /// <param name="passages">Whether empty openings are imported (only those without a sill are passages).</param>
    /// <exception cref="ArgumentNullException"><paramref name="openings"/> is <c>null</c>.</exception>
    public IReadOnlyList<ThresholdModel> Doorways(IEnumerable<OpeningModel> openings, bool doors, bool passages)
    {
        ArgumentNullException.ThrowIfNull(openings);
        var result = new List<ThresholdModel>();
        foreach (OpeningModel opening in openings)
        {
            bool isDoor = opening.Definition.Category == OpeningCategory.Door;
            bool isPassage = opening.Definition.Category == OpeningCategory.EmptyOpening && opening.Attributes.SillHeightMm <= 0;
            if (!(isDoor && doors) && !(isPassage && passages))
                continue;

            OpeningPlacement placement = opening.Placement;
            Vector2 along = Vector2.Normalize(placement.WallDirection);
            var left = new Vector2(-along.Y, along.X);
            double halfWidth = placement.WidthMm / 2;
            double halfDepth = placement.ThicknessMm / 2;
            Vector2 c = placement.CenterOnWallMm;
            var corners = new[]
            {
                c - along * halfWidth - left * halfDepth,
                c + along * halfWidth - left * halfDepth,
                c + along * halfWidth + left * halfDepth,
                c - along * halfWidth + left * halfDepth
            };

            Vector2 leftPoint = c + left * (halfDepth + ProbeMm);
            Vector2 rightPoint = c - left * (halfDepth + ProbeMm);
            bool swingsRight = opening.Handing?.SwingSide == SwingSide.Right;
            result.Add(new ThresholdModel(
                opening.Id, opening.Marker.Handle, new FloorBoundary(new FloorLoop(corners)),
                swingsRight ? rightPoint : leftPoint,
                swingsRight ? leftPoint : rightPoint));
        }

        return result;
    }

    /// <summary>
    /// The finish of a threshold: <paramref name="fixedFinish"/> when given, otherwise the finish
    /// at its swing point, otherwise at its other point; <c>null</c> when neither room has one.
    /// </summary>
    /// <param name="threshold">The doorway.</param>
    /// <param name="finishAt">Finish (code and thickness) of the floor at a plan point, or <c>null</c>.</param>
    /// <param name="fixedFinish">One finish for every threshold, or <c>null</c>.</param>
    /// <exception cref="ArgumentNullException">An argument other than <paramref name="fixedFinish"/> is <c>null</c>.</exception>
    public static (string Code, double ThicknessMm)? FinishOf(
        ThresholdModel threshold,
        Func<Vector2, (string Code, double ThicknessMm)?> finishAt,
        (string Code, double ThicknessMm)? fixedFinish = null)
    {
        ArgumentNullException.ThrowIfNull(threshold);
        ArgumentNullException.ThrowIfNull(finishAt);
        return fixedFinish ?? finishAt(threshold.SwingPointMm) ?? finishAt(threshold.OtherPointMm);
    }
}
