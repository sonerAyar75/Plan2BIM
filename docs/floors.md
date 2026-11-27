# Floors: slabs and floor finishes {#floors}

[TOC]

## Goal

A storey has a structural slab and, on top of it, the screed and the finish of every room
(carpet, ceramic, parquet, marble). In Revit all of them are **Floor** elements laid one above the
other. The drawing says where each floor is and what it is made of; the program works out the
heights from one value of the storey, so slab, screed and finish always fit together.

The model follows the order of the site: the slab is cast, the walls are built on it, then screed
and finish are laid between the walls, set out from the +1 m line on the walls. So the level is
the slab top, the walls start on it, and the finished floor, from which doors, sills and the
+1 m line are measured, lies one build-up higher. Quantities follow: walls from slab to slab,
screed and finish over the net room areas.

## Decisions

| # | Topic | Decision |
|---|-------|----------|
| 1 | Outline | A closed `LWPOLYLINE` (arcs kept) or a `CIRCLE` on a floor layer. |
| 2 | Slab | Layer `FLOOR-STRUCTURAL-<cm>`: a structural slab of that thickness, `FLOOR-STRUCTURAL-15` → 150 mm. |
| 3 | Finish | Layer `FLOOR-FINISH-<code>-<cm>`: a finish with that code and thickness, `FLOOR-FINISH-CARPET-2` → carpet, 20 mm. |
| 4 | Holes | An outline inside another one on the same layer is a hole (shaft, stair); an outline inside a hole is a floor again. |
| 5 | Level | The storey level is the **top of the slab**; the walls stand on it. |
| 6 | Build-up | One value per storey: the height from the slab top to the finished floor (default 7 cm). |
| 7 | Screed | Not drawn: build-up − finish. It changes with the finish, as on site. |
| 8 | Screed and finish in Revit | **One floor** per finish outline, with a type of two layers: screed and finish. |
| 9 | Slab in Revit | One structural floor per slab outline; its top is at the level. |
| 10 | Finish code | Mapped to a Revit floor type in the settings dialog; the import makes a type of it with the thicknesses of the drawing. |
| 11 | Level | Floors are placed on the Base Level of the import. |
| 12 | Finish outline | Drawn between the wall faces; a finish running under a wall is a warning. |
| 13 | Doors and windows | Stand on the finished floor: doors and sills are raised by the build-up, the wall under a door is opened down to the slab (see @ref openings). |
| 14 | Wall top | With a top level, walls end under the slab above: attached to it when it is in the model, else by the *Slab above* thickness (default: the thickest slab of the drawing). |

## Heights

```
 finished floor ═══════════════════════════════  +build-up  top of the finish (+7 cm)
   finish   carpet 2 cm   │ ceramic 1 cm  ║ wall   layer:   FLOOR-FINISH-<code>-<cm>
   screed   5 cm          │ 6 cm          ║        worked out: build-up − finish
 level (storey) ───────────────────────────────  0          top of the slab
   slab     reinforced concrete 15 cm            layer:   FLOOR-STRUCTURAL-<cm>
 ─────────────────────────────────────────────  −15 cm
```

The slab keeps one height for the whole storey; rooms with different finishes get different
screeds. `FloorBuildUpCalculator` holds this rule (`SlabTopOffsetMm`, `FinishTopOffsetMm`,
`ForFinish`).

## Level marks

Finishes of different thickness on one level need no mark: the screed takes up the difference
(marble next to carpet, ceramic next to parquet). Deliberate level changes do: two steps up to a
raised area, a bath a little lower. They are given by **level marks**, blocks on `FLOOR-LEVEL`
(`DxfFloorReader.LevelMarkLayers`) with an attribute holding the level in metres, as drawings write
it: `±0.00`, `+0.30`, `-0.02` (also `+-0.00`, `%%p0.00`, a decimal comma). The first attribute that
reads as a level is used; a text on the layer works too. A block or text that gives no level is
reported (`InvalidLevelMark`) and ignored.

| | |
|-|-|
| Storey datum | The level written most often (`LevelMarkPlanner.Datum`), the nearest to zero when tied: `±0.00` on the ground floor, `+3.50` on an upper floor. It is the finished floor of the storey, level + build-up |
| Area | A mark belongs to the drawn finish it stands in, else to the room given a finish by its label |
| Offset | Mark − datum: on a `+3.50` storey a `+3.80` area lies 30 cm higher |
| Heights | The finish top moves by the offset; the slab stays at the level and the screed takes up the difference (`FloorBuildUp.LevelOffsetMm`, `TopOffsetMm`) |
| Thresholds | At the level of the side whose finish they take |

```
 +0.30  ══════════            raised area: screed 7 + 30 − 1 = 36 cm
 ±0.00  ──────────╗══════     storey: screed 7 − 1 = 6 cm
 -0.02            ╚══════     bath: screed 7 − 2 − 1 = 4 cm
 level  ─────────────────     slab top, the same everywhere
```

An area with marks of different levels stays on the datum (`ConflictingLevelMarks`, warning); a
mark in no finish area is reported (`LevelMarkOutsideFinishes`). An area lowered so far that its
finish does not fit above the slab gets no finish (`LoweredBelowSlab`, error): the slab must be
lowered there (a sunken slab), which is not done yet; a thin screed is a warning as usual. The
summary lists the datum and the areas off it (*Level marks*).

## Layer names

`FloorLayerRule` reads the layer names:

| Layer | Kind | Code | Thickness |
|-------|------|------|-----------|
| `FLOOR-STRUCTURAL-15` | slab | | 150 mm |
| `FLOOR-STRUCTURAL-12.5` | slab | | 125 mm |
| `FLOOR-FINISH-CARPET-2` | finish | `CARPET` | 20 mm |
| `FLOOR-FINISH-CERAMIC-ANTISLIP-1` | finish | `CERAMIC-ANTISLIP` | 10 mm |
| `FLOOR-15`, `FLOOR-FINISH-CARPET` | not readable: error, outlines ignored | | |

The last part is the thickness in centimetres (`.` or `,` for decimals); everything between the
finish keyword and the thickness is the code. Names are case-insensitive. The base name (`FLOOR`)
and the keywords (`STRUCTURAL`, `FINISH`) are data, so another office standard is another rule.

## Room finishes

A finish does not have to be drawn as an outline: a text on a finish layer, standing in a room,
gives the whole room that finish (`RoomFinishLabel`), and the text is the room name.

| Entity | Meaning |
|--------|---------|
| TEXT or MTEXT on `FLOOR-FINISH-CARPET-2` | The room it stands in gets carpet, 2 cm, over its whole outline; the text names the room |
| closed polyline on `FLOOR-FINISH-<code>-<cm>` | A finish drawn as an outline, as before; it wins over the labels of its room |
| line or polyline on `ROOM-SEPARATION` | Closes a room where there is no wall (an open kitchen); arcs count as their chords |

The room outlines come from the model, not the drawing: in Revit the rooms bounded by the wall
faces, columns and room separation lines (doorways do not join rooms). So the walls must be in the
model, or imported at the same time. A label belongs to the smallest room containing it; a room
with a drawn finish keeps it, so a room with a special part (a shower tray) is drawn whole.

In the import (`FloorImportModule.Create`, after the walls and columns):

1. The host places the rooms of the level (`IRoomHost.PlaceRooms`; in Revit `RevitRoomHost`): it
   draws the separation lines that are not there yet in a floor plan view of the level (without
   such a view they are skipped, with a note), regenerates, places a room in every enclosed area
   without one (`NewRooms2`; rooms already in the model are kept) and reads every room outline at
   the wall faces (`SpatialElementBoundaryLocation.Finish`; arcs keep their bulge, columns become
   holes).
2. `RoomFinishMatcher` gives the rooms their labels.
3. Each room gets a finish floor over its outline (`FloorCreationRequestFactory.FromRooms`, id
   `RF-<room id>`), at the finished floor, with the type of the label's code; a finish already in
   the model is not created again.
4. A room whose finish is in the model is described (`IRoomHost.DescribeRoom`): its name (the
   label text, when not empty) and *Floor Finish* (the code). Its base stays at the level: a
   *Base Offset* above the *Computation Height* of the level (0 in many templates) makes Revit
   refuse the room ("Room's lower offset is above the Computation Height"), which then shows no
   area.

The summary shows a *Room finishes* section (rooms on the level, placed now, separation lines,
rooms given a finish) and the room issues. The *Floors* page switches room finishes off (see *Settings*).

## Floor zones

A room may have parts with a finish of their own: a dark marble floor with a light marble border
around a parquet middle. The parts are closed outlines on `FLOOR-ZONE` (`DxfFloorReader.ZoneLayers`),
all on that layer whatever their material, and each takes the finish of the label standing in it
(`FloorZonePlanner`):

| Rule | Detail |
|------|--------|
| Nesting | Zone outlines lie inside one another or apart; crossing or coinciding outlines are an error, both left out |
| Labels | A label belongs to the smallest zone containing it; labels in no zone are room labels as before |
| Area | A zone is its outline less the labelled zones directly inside it (an unlabelled zone in between is skipped) |
| Finish | The zone's labels, the first text names it; none is a warning, different finishes an error, and the zone keeps the finish around it |
| Checks | Zones become finishes (`FloorFinishModel.ZoneName`, ids `Z001`, ...) checked like drawn ones: build-up, level marks, slab, walls; a zone overlapping a drawn finish is an error |
| Room | The room's finish is laid around its outermost zones (`FloorImportModule.CutZones`); the room itself is not divided |

Why one zone layer and labels: the outlines stay on one tidy layer, the material is changed by
moving a text to another finish layer, and the rule is the one of the rooms (outline + label).
Zones are created after the rooms are placed, so that each gets its room in *Comments*:

| Floor | Comments | Room's *Floor Finish* |
|-------|----------|-----------------------|
| Room finish | `103 Bedroom` (number and name) | all codes of the room, largest area first: `LAMINATE / CARPET / MARBLE` |
| Zone | `103 Bedroom - Border` (the zone's text) | |

A floor schedule grouped by *Comments* gives the finish areas of each room. A zone in no single
room is created without a room and reported (`ZoneOutsideRoom`); the room around it is not cut.

## Thresholds

The wall under a door is open down to the slab (see @ref openings), and so is a passage (an empty
opening without a sill); screed and finish run through the doorway. Each doorway gets a threshold
(`ThresholdPlanner`, after the room finishes):

| | |
|-|-|
| Outline | The doorway: opening width × wall thickness, at the finished floor |
| Finish | The finish of the room the leaf opens into (the side of the hinge circle), else of the other side; a drawn finish or a room given one by its label. Or one fixed finish for all (`FloorImportOptions.ThresholdCode`, for example marble) |
| Type | A threshold type of its own, `Threshold CARPET 20 mm + screed 50 mm (Carpet)`: select one threshold in Revit, *Select All Instances*, and give them all another type |
| Id | `TH-<opening id>`; a threshold already in the model is not created again |

Doorways without a finish on either side get no threshold; the summary (*Thresholds*) counts them.
The *Floors* page switches thresholds off or gives them one fixed finish (see *Settings*).

## Checks

| Check | Result |
|-------|--------|
| floor layer name not readable | `InvalidLayerName`, error, once per layer |
| open polyline on a floor layer | `NotClosed`, warning, ignored |
| outline whose normal is not ±Z (not in the plan) | `NotInPlan`, warning, ignored |
| closed polyline enclosing no area | `NoArea`, warning, ignored |
| outline crossing or touching itself (figure eight, pinched loop) | `SelfIntersecting`, error, ignored |
| hole touching the outline of its floor or another hole | `HoleTouchesOutline`, warning (Revit may refuse the floor) |
| two slabs overlap, or two finishes overlap | `Overlapping`, error, both left out |
| finish thicker than the build-up | `FinishThickerThanBuildUp`, error |
| screed thinner than the minimum (3 cm) or none | `ScreedTooThin`, warning |
| finish not entirely on a slab of the drawing | `FinishOutsideSlab`, warning (not checked when the drawing has no slabs) |
| finish reaching more than 5 mm into a wall footprint | `FinishUnderWall`, warning |
| room label inside a drawn finish outline, or in a room that has one | `LabelInDrawnFinish`, warning, the drawn outline is used |
| room label standing in no room | `LabelOutsideRooms`, warning, not used |
| room with labels of different finishes | `ConflictingLabels`, error, the room gets no finish |
| room with neither a label nor a drawn finish | `RoomWithoutFinish`, warning |
| block or text on `FLOOR-LEVEL` without a level | `InvalidLevelMark`, warning, ignored |
| area with level marks of different levels | `ConflictingLevelMarks`, warning, stays on the datum |
| level mark in no finish area | `LevelMarkOutsideFinishes`, warning, not used |
| area lowered below the room its finish needs above the slab | `LoweredBelowSlab`, error, no finish |
| zone outlines crossing or coinciding | `ZoneOutlinesCross`, error, both left out |
| zone without a label | `ZoneWithoutLabel`, warning, keeps the finish around it |
| zone with labels of different finishes | `ConflictingZoneLabels`, error, keeps the finish around it |
| zone not inside one room | `ZoneOutsideRoom`, warning, the room is not cut |

The finish of a room label is checked like a drawn one (thicker than the build-up, thin screed,
not on a slab). The checks of the rooms need the rooms of the model (`RoomFinishMatcher`).

Floors that only touch along an edge (neighbouring rooms) do not overlap. A vertex repeated in a
row is dropped before these checks.

Known limits: a hole is recognised only on the layer of its floor, so a shaft through slab and
finish is drawn on both layers; whether a finish lies on a slab is checked at the finish vertices,
so a finish covering a slab hole is not reported; outlines inside blocks and xrefs are not read.

Polylines are read in world coordinates (`DxfPlanCoordinates`): one with a −Z normal (drawn in a
UCS seen from below, or exploded from a mirrored block) stores mirrored vertices, which are turned
back, and its arcs change direction.

## In Revit

`FloorImportModule` (order 250, after the walls and columns, which bound the rooms) offers two categories, *Slabs* and *Floor
finishes*. Every slab and finish that passed the checks becomes a `FloorCreationRequest`:

| | Slab | Finish |
|-|------|--------|
| Revit floor | structural | not structural |
| Height offset from the level | 0 | +build-up |
| Layers of the type (top to bottom) | structure | finish, screed (only the finish when there is no screed) |
| Type made from | the slab type of the settings, or the default floor type | the type of its code in the finish type map, the row `*`, or the default floor type |
| Type name | `Slab 150 mm (Generic 300mm)` | `CARPET 20 mm + screed 50 mm (Carpet)` |

`RevitFloorTypeResolver` uses a type of that name when the project has one (so materials changed
by hand are kept), otherwise it duplicates the template and replaces its layers: a slab takes the
structural material of the template; a finish takes the material of its top layer for the finish
and of its second layer for the screed. The bottom layer is the core of the type. The template
name in brackets keeps types of different templates apart.

`RevitFloorWriter` builds the outline and the holes as curve loops (a bulge becomes an arc through
its middle point, `FloorCreateArgsMapper`), creates the floor on the level and sets its height
offset. A floor that is already in the model (same level, same kind, same centre within 10 mm and
area within 2 %) is not created again (`ExistingElementMatcher.FindFloor`).

## Settings

The *Floors* page of the settings dialog (`FloorSettingsSection`, kept in `FloorImportSettings`)
has the *Slabs* and *Floor finishes* check boxes, a *Heights and slab type* group, a *Finish
types* group and a *Rooms and thresholds* group:

| Setting | Default |
|---------|---------|
| Finished floor above the slab top (storey build-up; also raises doors and sills) | 7 cm |
| Thinnest screed without a warning | 3 cm |
| Slab types are made from | the default floor type |
| Finish types: one row per finish code of the DXF, and `*` | the default floor type |
| Lay the finish of a text on a finish layer over its whole room (locked, with a note, when there are no walls in the model and none in the import) | on |
| Thresholds under doors and passages (only with doors or empty openings imported) | on |
| Threshold finish: *(room the door opens into)*, a code of the DXF, or a code typed in (for example `MARBLE`; its type comes from the row `*`) | the room the door opens into |
| Thickness of a fixed threshold finish | 2 cm |

The summary lists the outlines not imported (errors) and the warnings, grouped by issue code
with their DXF locations.

## Classes

| Area | Types |
|------|-------|
| Layer names | `FloorLayerRule`, `FloorLayerName`, `FloorLayerKind` |
| Geometry | `FloorLoop` (vertices with bulges, tessellated points for checks), `FloorBoundary` (outer loop and holes) |
| DXF | `DxfFloorReader`, `DxfFloorReadResult` |
| Models | `SlabModel`, `FloorFinishModel`, `RoomFinishLabel`, `RoomSeparationLine` |
| Heights | `FloorBuildUpCalculator`, `FloorBuildUp` |
| Level marks | `LevelMark`, `LevelMarkParser`, `LevelMarkPlanner` |
| Floor zones | `FloorZoneOutline`, `FloorZonePlanner` |
| Checks | `FloorInterpreter`, `FloorInterpretation`, `FloorFinishPlan`, `RoomFinishPlan`, `FloorIssue`, `FloorIssueCode`, `FloorIssueSeverity` |
| Thresholds | `ThresholdPlanner`, `ThresholdModel` |
| Rooms | `RoomOutline`, `RoomFinishMatcher`, `RoomFinishMatch`, `RoomFinishAssignment`, `IRoomHost`, `RoomPlacement`, `RoomDescription`, `InMemoryRoomHost`, `RevitRoomHost` |
| Requests | `FloorCreationRequest`, `FloorCreationRequestFactory`, `FloorTypeProperties`, `FloorTypeLayer`, `FloorTypeLayerRole`, `FloorCreationValidator`, `FloorCreationResult`, `IFloorCreator`, `InMemoryFloorCreator` |
| Module and options | `FloorImportModule`, `FloorImportOptions`, `FloorImportSettings`, `FloorFinishTypeMap`, `ExistingFloor` |
| Revit | `FloorCreateArgsMapper`, `FloorCreateArgs`, `FloorCurveArgs`, `FloorTypeNaming`, `RevitFloorTypeResolver`, `RevitFloorWriter`, `RevitFloorCreator` |
| Add-in | `FloorSettingsSection` |

## Status

Done: reading, checks, heights, requests, the module, the Revit writer and type resolver and the
settings, covered by the tests in `DxfToRevit.Tests/Floors` and `DxfToRevit.Revit.Tests/Mapping`.
Not yet tried in Revit on a real project. Possible next steps: saving the finish type map to a
file (like the opening type map), and storeys other than the Base Level.
