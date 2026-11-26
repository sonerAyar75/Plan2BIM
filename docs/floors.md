# Floors: slabs and floor finishes {#floors}

[TOC]

## Goal

A storey has a structural slab and, on top of it, the screed and the finish of every room
(carpet, ceramic, parquet, marble). In Revit all of them are **Floor** elements laid one above the
other. The drawing says where each floor is and what it is made of; the program works out the
heights from one value of the storey, so slab, screed and finish always fit together.

## Decisions

| # | Topic | Decision |
|---|-------|----------|
| 1 | Outline | A closed `LWPOLYLINE` (arcs kept) or a `CIRCLE` on a floor layer. |
| 2 | Slab | Layer `FLOOR-STRUCTURAL-<cm>`: a structural slab of that thickness, `FLOOR-STRUCTURAL-15` → 150 mm. |
| 3 | Finish | Layer `FLOOR-FINISH-<code>-<cm>`: a finish with that code and thickness, `FLOOR-FINISH-CARPET-2` → carpet, 20 mm. |
| 4 | Holes | An outline inside another one on the same layer is a hole (shaft, stair); an outline inside a hole is a floor again. |
| 5 | Level | The storey level is the **top of the finished floor**. |
| 6 | Build-up | One value per storey: the depth from the level to the top of the slab (default 7 cm). |
| 7 | Screed | Not drawn: build-up − finish. It changes with the finish, as on site. |
| 8 | Screed and finish in Revit | **One floor** per finish outline, with a type of two layers: screed and finish. |
| 9 | Slab in Revit | One structural floor per slab outline; its top is at level − build-up. |
| 10 | Finish code | Mapped to a Revit floor type by a table (like the door and window types). |

## Heights

```
 level (storey) ═════════════════════════════  0          top of the finish
   finish   carpet 2 cm   │ ceramic 1 cm         layer:   FLOOR-FINISH-<code>-<cm>
   screed   5 cm          │ 6 cm                 worked out: build-up − finish
 ─────────────────────────────────────────────  −build-up  top of the slab (−7 cm)
   slab     reinforced concrete 15 cm            layer:   FLOOR-STRUCTURAL-<cm>
 ─────────────────────────────────────────────  −22 cm
```

The slab keeps one height for the whole storey; rooms with different finishes get different
screeds. `FloorBuildUpCalculator` holds this rule (`SlabTopOffsetMm`, `ForFinish`).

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

Floors that only touch along an edge (neighbouring rooms) do not overlap. A vertex repeated in a
row is dropped before these checks.

Known limits: a hole is recognised only on the layer of its floor, so a shaft through slab and
finish is drawn on both layers; whether a finish lies on a slab is checked at the finish vertices,
so a finish covering a slab hole is not reported; outlines inside blocks and xrefs are not read.

Polylines are read in world coordinates (`DxfPlanCoordinates`): one with a −Z normal (drawn in a
UCS seen from below, or exploded from a mirrored block) stores mirrored vertices, which are turned
back, and its arcs change direction.

## Classes

| Area | Types |
|------|-------|
| Layer names | `FloorLayerRule`, `FloorLayerName`, `FloorLayerKind` |
| Geometry | `FloorLoop` (vertices with bulges, tessellated points for checks), `FloorBoundary` (outer loop and holes) |
| DXF | `DxfFloorReader`, `DxfFloorReadResult` |
| Models | `SlabModel`, `FloorFinishModel` |
| Heights | `FloorBuildUpCalculator`, `FloorBuildUp` |
| Checks | `FloorInterpreter`, `FloorInterpretation`, `FloorFinishPlan`, `FloorIssue`, `FloorIssueCode`, `FloorIssueSeverity` |

## Status

Done: reading, checks and heights in `DxfToRevit.Core/Floors`, covered by the tests in
`DxfToRevit.Tests/Floors`. Next: the creation request and the in-memory creator, the floor import
module (see @ref import_modules), the Revit writer and type resolver (one writer for slabs and
finishes), the finish type map and the settings section (build-up depth, slab type).
