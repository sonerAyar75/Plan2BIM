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

    /// <summary>A closed outline that encloses no area, for example only two straight vertices (warning; it is ignored).</summary>
    NoArea,

    /// <summary>An outline that crosses or touches itself (error; it is ignored).</summary>
    SelfIntersecting,

    /// <summary>A hole that touches the outline of its floor or another hole; Revit may refuse the floor (warning).</summary>
    HoleTouchesOutline,

    /// <summary>Two slabs, or two finishes, overlap (error, both).</summary>
    Overlapping,

    /// <summary>A finish does not lie on any slab (warning).</summary>
    FinishOutsideSlab,

    /// <summary>A finish runs under a wall: screed and finish are laid between the walls (warning).</summary>
    FinishUnderWall,

    /// <summary>A finish is thicker than the storey build-up (error).</summary>
    FinishThickerThanBuildUp,

    /// <summary>The screed below a finish is thinner than the minimum, or missing (warning).</summary>
    ScreedTooThin,

    /// <summary>A room label stands inside a drawn finish outline, which is used instead (warning).</summary>
    LabelInDrawnFinish,

    /// <summary>A room label stands in no room (warning; it is not used).</summary>
    LabelOutsideRooms,

    /// <summary>A room has labels of different finishes (error; the room gets no finish).</summary>
    ConflictingLabels,

    /// <summary>A room has neither a label nor a drawn finish (warning; it gets no finish).</summary>
    RoomWithoutFinish,

    /// <summary>A block or text on a level mark layer gives no level such as ±0.00 (warning; it is ignored).</summary>
    InvalidLevelMark,

    /// <summary>An area has level marks of different levels (warning; it stays on the storey's finished floor).</summary>
    ConflictingLevelMarks,

    /// <summary>A level mark stands in no finish area (warning; it is not used).</summary>
    LevelMarkOutsideFinishes,

    /// <summary>A lowered area leaves no room for its finish above the slab (error; the area gets no finish).</summary>
    LoweredBelowSlab,

    /// <summary>Two zone outlines cross each other instead of lying one inside the other (error; both are left out).</summary>
    ZoneOutlinesCross,

    /// <summary>A zone has no label (warning; it keeps the finish around it).</summary>
    ZoneWithoutLabel,

    /// <summary>A zone has labels of different finishes (error; it keeps the finish around it).</summary>
    ConflictingZoneLabels,

    /// <summary>A zone does not lie inside one room (warning; the room's finish is not cut around it).</summary>
    ZoneOutsideRoom
}
