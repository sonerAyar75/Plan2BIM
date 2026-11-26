namespace DxfToRevit.Core.Floors;

/// <summary>Kind of a <see cref="FloorIssue"/>.</summary>
public enum FloorIssueCode
{
    /// <summary>A floor layer whose name gives no kind or thickness (error).</summary>
    InvalidLayerName,

    /// <summary>An open polyline on a floor layer (warning; it is ignored).</summary>
    NotClosed,

    /// <summary>An outline on a floor layer whose normal is not ±Z, so it does not lie in the plan (warning; it is ignored).</summary>
    NotInPlan,

    /// <summary>Two slabs, or two finishes, overlap (error, both).</summary>
    Overlapping,

    /// <summary>A finish does not lie on any slab (warning).</summary>
    FinishOutsideSlab,

    /// <summary>A finish is thicker than the storey build-up (error).</summary>
    FinishThickerThanBuildUp,

    /// <summary>The screed below a finish is thinner than the minimum, or missing (warning).</summary>
    ScreedTooThin
}
