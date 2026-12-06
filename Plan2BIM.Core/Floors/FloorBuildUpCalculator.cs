using Plan2BIM.Core.Geometry;
namespace Plan2BIM.Core.Floors;

/// <summary>
/// Links storey, slab, screed and finish, in the order they are built: the slab, the walls on it,
/// then screed and finish between the walls. The storey level is the top of the slab; the storey
/// build-up is the height from the slab top up to the finished floor:
/// <code>
/// finished floor ══════  +build-up      top of finish
///   finish   (layer)                    FLOOR-FINISH-&lt;code&gt;-&lt;cm&gt;
///   screed   build-up − finish
/// level ───────────────  0              top of slab
///   slab     (layer)                    FLOOR-STRUCTURAL-&lt;cm&gt;
/// </code>
/// The slab keeps one level for the whole storey; the screed takes up the difference between
/// finishes, as on site. Doors and windows stand on the finished floor.
/// </summary>
public sealed class FloorBuildUpCalculator
{
    /// <summary>Creates the calculator.</summary>
    /// <param name="buildUpDepthMm">Height from the slab top (the level) to the finished floor, in millimetres (0 or more).</param>
    /// <param name="minScreedMm">Thinnest screed that does not raise a warning, in millimetres (0 or more).</param>
    /// <param name="maxScreedMm">Thickest screed that does not raise a warning, in millimetres (0 or more).</param>
    /// <exception cref="ArgumentOutOfRangeException">A value is negative or not a number.</exception>
    public FloorBuildUpCalculator(double buildUpDepthMm, double minScreedMm = DefaultMinScreedMm, double maxScreedMm = DefaultMaxScreedMm)
    {
        if (!(buildUpDepthMm >= 0))
            throw new ArgumentOutOfRangeException(nameof(buildUpDepthMm));
        if (!(minScreedMm >= 0))
            throw new ArgumentOutOfRangeException(nameof(minScreedMm));
        if (!(maxScreedMm >= 0))
            throw new ArgumentOutOfRangeException(nameof(maxScreedMm));

        BuildUpDepthMm = buildUpDepthMm;
        MinScreedMm = minScreedMm;
        MaxScreedMm = maxScreedMm;
    }

    /// <summary>Default storey build-up: 70 mm.</summary>
    public const double DefaultBuildUpDepthMm = 70.0;

    /// <summary>Default thickest screed: 150 mm; a thicker one usually needs a lightweight fill under it.</summary>
    public const double DefaultMaxScreedMm = 150.0;

    /// <summary>Default thinnest screed: 30 mm.</summary>
    public const double DefaultMinScreedMm = 30.0;

    /// <summary>Height from the slab top (the level) to the finished floor, in millimetres.</summary>
    public double BuildUpDepthMm { get; }

    /// <summary>Thinnest screed that does not raise a warning, in millimetres.</summary>
    public double MinScreedMm { get; }

    /// <summary>Thickest screed that does not raise a warning, in millimetres.</summary>
    public double MaxScreedMm { get; }

    /// <summary>Offset of the slab top from the level, in millimetres: 0 (slab steps add their own, <see cref="SlabModel.TopOffsetMm"/>).</summary>
    public double SlabTopOffsetMm => 0;

    /// <summary>Offset of the finish top (the finished floor) from the level, in millimetres: the build-up.</summary>
    public double FinishTopOffsetMm => BuildUpDepthMm;

    /// <summary>Works out the screed under a finish.</summary>
    /// <param name="finishThicknessMm">Finish thickness in millimetres.</param>
    /// <param name="levelOffsetMm">
    /// Level of the area above (positive) or below (negative) the storey's finished floor, from its
    /// level mark, in millimetres: a raised area gets a thicker screed, a lowered one a thinner screed.
    /// </param>
    /// <param name="slabOffsetMm">
    /// Offset of the slab top under the area from the level, in millimetres: the drop (negative) or
    /// rise of a slab step, 0 on the slab of the storey. A dropped slab gives a thicker screed.
    /// </param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="finishThicknessMm"/> is not positive, or an offset is not finite.</exception>
    public FloorBuildUp ForFinish(double finishThicknessMm, double levelOffsetMm = 0, double slabOffsetMm = 0)
    {
        if (!(finishThicknessMm > 0))
            throw new ArgumentOutOfRangeException(nameof(finishThicknessMm));
        if (!double.IsFinite(levelOffsetMm))
            throw new ArgumentOutOfRangeException(nameof(levelOffsetMm));
        if (!double.IsFinite(slabOffsetMm))
            throw new ArgumentOutOfRangeException(nameof(slabOffsetMm));

        return new FloorBuildUp(BuildUpDepthMm, finishThicknessMm, BuildUpDepthMm + levelOffsetMm - slabOffsetMm - finishThicknessMm)
        {
            LevelOffsetMm = levelOffsetMm,
            SlabOffsetMm = slabOffsetMm
        };
    }

    /// <summary>Whether the finish fits but its screed is thinner than <see cref="MinScreedMm"/>.</summary>
    /// <param name="buildUp">Build-up of a finish.</param>
    /// <exception cref="ArgumentNullException"><paramref name="buildUp"/> is <c>null</c>.</exception>
    public bool IsScreedTooThin(FloorBuildUp buildUp)
    {
        ArgumentNullException.ThrowIfNull(buildUp);
        return buildUp.Fits && buildUp.ScreedThicknessMm < MinScreedMm - 1e-6;
    }

    /// <summary>Whether the screed is thicker than <see cref="MaxScreedMm"/>, for example over a slab dropped deeper than the area.</summary>
    /// <param name="buildUp">Build-up of a finish.</param>
    /// <exception cref="ArgumentNullException"><paramref name="buildUp"/> is <c>null</c>.</exception>
    public bool IsScreedTooThick(FloorBuildUp buildUp)
    {
        ArgumentNullException.ThrowIfNull(buildUp);
        return buildUp.ScreedThicknessMm > MaxScreedMm + 1e-6;
    }

    /// <summary>The warnings about the screed of an area: thinner or thicker than the limits; none when it fits them.</summary>
    /// <param name="buildUp">Build-up of the area.</param>
    /// <param name="name">Name of the area for the message.</param>
    /// <param name="handle">Drawing handle for the issue.</param>
    /// <param name="location">Location for the issue.</param>
    public IEnumerable<FloorIssue> ScreedWarnings(FloorBuildUp buildUp, string name, string? handle, Vector2 location)
    {
        if (IsScreedTooThin(buildUp))
        {
            yield return FloorIssue.Warning(
                FloorIssueCode.ScreedTooThin, handle, location,
                $"{name} leaves {Math.Max(0, buildUp.ScreedThicknessMm) / 10.0:0.#} cm of screed, " +
                $"less than {MinScreedMm / 10.0:0.#} cm.");
        }
        else if (IsScreedTooThick(buildUp))
        {
            yield return FloorIssue.Warning(
                FloorIssueCode.ScreedTooThick, handle, location,
                $"{name} needs {buildUp.ScreedThicknessMm / 10.0:0.#} cm of screed, more than " +
                $"{MaxScreedMm / 10.0:0.#} cm; a lightweight fill under the screed may be needed.");
        }
    }
}
