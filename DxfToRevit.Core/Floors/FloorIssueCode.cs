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
    ZoneOutsideRoom,

    /// <summary>A slab step has slab levels of different values (error; it stays a hole of its slab).</summary>
    ConflictingSlabLevels,

    /// <summary>A hole of a slab has level marks or a slab level at the slab's own level (warning; it stays a hole).</summary>
    SlabStepAtSlabLevel,

    /// <summary>A slab level stands on a slab, not in an outline inside it (warning; it is not used).</summary>
    SlabLevelOutsideStep,

    /// <summary>A slab step is lowered or raised by more than the slab's thickness (warning; the two parts do not touch).</summary>
    SlabStepDeeperThanSlab,

    /// <summary>A finish lies partly on a slab step and partly beside it (warning; its screed follows the main slab).</summary>
    FinishAcrossSlabStep,

    /// <summary>The screed under a finish is thicker than the thickest screed (warning; a fill may be needed).</summary>
    ScreedTooThick,

    /// <summary>The outlines of a raised floor coincide and no label tells which is the top (warning; not made).</summary>
    RaisedTopUnclear,

    /// <summary>A raised floor has more than a top and one side cladding outline (warning; the extra one is ignored).</summary>
    ExtraRaisedOutline,

    /// <summary>A side cladding is drawn closer to the body than it is thick (warning; it reaches into the body).</summary>
    SideCladdingIntoBody,

    /// <summary>A raised floor has no level mark above the storey's on it (warning; it is not raised).</summary>
    RaisedWithoutLevel,

    /// <summary>A sloped area has no drain inside it (warning; it stays flat).</summary>
    SlopeWithoutDrain,

    /// <summary>A sloped area has more than one drain (warning; the extra ones are ignored).</summary>
    ExtraDrain,

    /// <summary>A drain has no level mark, or marks of different levels (warning; the area stays flat).</summary>
    DrainWithoutLevel,

    /// <summary>A line in a sloped area does not run from a corner to the drain (warning; ignored).</summary>
    SlopeLineNotConnected,

    /// <summary>The creases of a sloped area cross each other (error; the area stays flat).</summary>
    SlopeLinesCross,

    /// <summary>A drain does not lie below the edges of its area (warning; the area stays flat).</summary>
    SlopeNotDown,

    /// <summary>A slope is gentler than 1 % or steeper than 3 % (warning).</summary>
    SlopeOutOfRange,

    /// <summary>A sloped area has no label and no room finish around it (warning; it gets no floor).</summary>
    SlopeWithoutFinish,

    /// <summary>A ramp has no running line (error; not made).</summary>
    RampWithoutLine,

    /// <summary>A ramp has more than one line in it (error; not made).</summary>
    ExtraRampLine,

    /// <summary>A ramp's running line does not reach both of its ends (warning).</summary>
    RampLineShort,

    /// <summary>A ramp lacks a level mark at an end of its running line, or has marks of different levels there (error; not made).</summary>
    RampWithoutLevels,

    /// <summary>A ramp has the same level at both ends (error; not made).</summary>
    RampFlat,

    /// <summary>A ramp is steeper than 8 % (warning) or 12 % (error; not made).</summary>
    RampTooSteep,

    /// <summary>A ramp is narrower than 120 cm (warning).</summary>
    RampNarrow,

    /// <summary>A ramp without a body rises more than its screed can take (error; not made).</summary>
    RampNeedsBody
}
