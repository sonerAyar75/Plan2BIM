# Centerline pipeline {#pipeline}

`Plan2BIM.Core.Pipeline.CenterLinePipeline` turns the wall lines of a drawing (DXF or DWG) into
centre lines and closed wall footprints, and reads the columns. `Analyze(path)` returns the
result without writing anything; `AnalyzeDrawing(path, placement)` keeps the drawing with it.

## Input conventions

| Element | DXF representation |
|---------|--------------------|
| Wall face | `LINE`, or a polyline's straight segment, on a layer `WALL` or `WALL-*` |
| Curved wall face | `ARC`, a polyline's arc segment or a `CIRCLE` on a wall layer |
| Wall thickness | Layer suffix in centimetres: `WALL-15` → 150 mm, `WALL-20` → 200 mm |
| Column | Closed `LWPOLYLINE` or `CIRCLE` on `COLUMN`, `COLUMNS` or `COLUMN-*` |
| Door, window, empty opening | Rectangular (dynamic) block `door`, `window` or `opening` on the wall (see @ref openings) |
| Units | Any; scaled to millimetres before the stages (see *Units* in stage 1) |

Only wall lines whose layer carries a thickness code take part in face pairing.

The layer names above are the default `LayerRules`: a `WallLayerRule` with the base name `WALL`
and a `ColumnLayerRule` with the names `COLUMN`, `COLUMNS` and the prefix `COLUMN-`. Both take
their names as data (for example `new WallLayerRule(new[] { "A-WALL" })` for `A-WALL-20`), and
`new CenterLinePipeline(openingDefinitions, layerRules)` passes them to the line classifier, the
wall models and the column reader. Doors, windows and openings are recognised by block name through
`OpeningDefinitionRegistry`.

`Analyze` returns the result only; `AnalyzeDrawing` returns a `AnalyzedDrawing`, the analysed drawing
with its analysis, which is the input of the import modules (see @ref import_modules).

## Stages

\dot
digraph stages {
  rankdir=LR;
  node [shape=box, style="rounded,filled", fillcolor="#f4f6f8", color="#8a96a3", fontname="Helvetica", fontsize=10];
  edge [color="#5f6b78"];
  s1 [label="1. Load and\nclassify"]; s2 [label="2. Face\npairing"]; s3 [label="3. Wall\nmodels"];
  s4 [label="4. Open-side\nbridging"]; s5 [label="5. Junctions"]; s6 [label="6. Collinear\nmerge"];
  s7 [label="7. Footprints", fillcolor="#e6f4ea"]; s8 [label="8. Columns", fillcolor="#e6f4ea"];
  s1 -> s2 -> s3 -> s4 -> s5 -> s6 -> s7;
  s1 -> s8;
}
\enddot

### 1. Load and classify

`DrawingReader` reads the file once with the source for its extension (see @ref architecture):
`DxfDrawingSource` reads a DXF with netDxf, `DwgDrawingSource` a DWG with ACadSharp, both into the
same `PlanDrawing` (layers, lines, arcs, circles, polylines, texts, blocks with their attributes, a
stretched dynamic block under the name of its dynamic block; other entities are left out and
counted in `Result.SkippedEntities`), so every reader works on both.

**Units.** The sources keep the drawing's own coordinates and give the unit the file declares
(`INSUNITS`, `PlanDrawing.Unit`), which is often wrong: a metric template declares millimetres
and a drawing in centimetres keeps it. `DrawingUnitResolver` measures the real unit from the wall
layers: the nearest parallel line beside a wall line on `WALL-20` should be 200 mm away, so it
votes for the unit that makes it so (within 5 %); a unit wins with at least two votes and more
than half of them. The unit used is the user's choice (`CenterLinePipeline.Unit`), else the
measured one, else the declared one, else millimetres (`Result.Units`, with a warning when they
disagree). `PlanDrawing.InMillimetres` then scales every entity; a block reference keeps its block
in block units and multiplies its scale factors. Everything after this step, the placement of a
linked drawing included, is in millimetres. Attribute values (`HEIGHT`, `SILL_HEIGHT`) are text
and are not scaled: they are millimetres in every drawing.

A linked drawing is placed
(`PlanDrawing.Place`) and the user's layers are read as Plan2BIM layers (`DrawingLayerMapping`) before
the readers see it.
`LineImportService` extracts the `LINE` entities
(`PlanGeometryReader`) and classifies each by layer (`LineClassifier` + `WallLayerRule`):
wall or not, and the encoded thickness. On the wall layers the polylines' straight segments are
lines too, and their arcs, the `ARC` and the `CIRCLE` entities are arcs (`PlanGeometryReader.ReadCurves`).

### 2. Face pairing

`WallFacePairFinder` compares every pair of wall lines. A candidate pair must be on the same
layer, parallel (within 0.1°), overlap along their length and be one wall thickness apart
(±1 mm). When one line has two partners over the same stretch, all of those candidates are
rejected and reported as *ambiguities* instead of guessing.

### 3. Wall models

`WallModelManager.CreateFromFacePair` trims both faces to their overlapping stretch
(`SegmentOverlapGeometry`) and places the centre line midway between them.

### 4. Open-side bridging

Pairing only yields centre lines where both faces overlap, so a wall with a niche, door frame or
column pocket on one side gets a broken centre line. `OpenSideCenterLineBridger` groups collinear
centre lines of the same layer and thickness and closes a gap when at least one *original* face
runs continuously across it, or when the gap lies inside an opening marker (door, window or
opening block). Wall ends inside a marker are extended to its far edge. If both faces are
interrupted and no marker covers the gap, the gap is kept and reported as an *unmarked gap*
warning (unless a column or a crossing wall fills it). Jamb lines inside markers are removed
before face pairing (`OpeningRegionFilter`), and after the footprints are built the markers are
attached to their host walls (`OpeningInterpreter`).

### 5. Junctions

`WallCenterLineJunctionProcessor` extends centre line ends to the intersections of their
supporting lines:

- intersection outside both segments → **L junction**, both ends extended;
- intersection on one segment only → **T junction**, the other line (the branch) is extended;
- intersection on both segments → already joined.

Each extension is limited by `JunctionExtensionLimit` so unrelated walls are not joined:

```
L = (T_other / 2) / tan(α / 2) + 5 mm
```

where `T_other` is the thickness of the crossing wall and `α` the acute angle between the walls
(clamped at 5°). At 90° the limit is about half the crossing wall thickness; it grows as the
angle gets sharper.

### 6. Collinear merge

`CollinearCenterLineMerger` merges collinear pieces of **equal thickness** whose gap is at most
5 mm. Pieces of different thickness on the same axis stay separate walls.

### 7. Footprints

`WallFootprintBuilder` offsets every centre line by ±T/2 into a closed rectangle (`WallSolid2D`).
These footprints are what the Revit add-in turns into walls.

### 8. Columns

`ColumnReader` reads closed polylines (flagged closed, or with first and last vertex within
1 mm) and circles on column layers, skipping sections below 100 mm² or circles below 10 mm radius.
Columns are numbered `C001`, `C002`, … See @ref columns.

Arcs, circles and polyline vertices are stored in the coordinate system of their normal; the
sources turn them into world coordinates seen from above, so an entity with a −Z normal (drawn in a
UCS seen from below, or exploded from a mirrored block) is read where it appears, its arcs running
the other way round (`PlanFacing.Down`). Entities whose normal is not ±Z are not in the plan
(`PlanFacing.Tilted`) and are skipped.

### Curved walls

`CurvedWallFinder` pairs the arcs of the wall layers: two arcs on one layer with the same centre
(within 2 mm), their radii the layer's thickness apart (within 2 mm) and overlapping angles are a
curved wall (`CurvedWall`) along their overlap, its centre line the arc between them (`Arc2D`).
A pair of full circles becomes two half walls, as Revit makes no closed wall in one piece. Arcs
without a pair are reported (`Result.UnpairedArcs`). Curved walls do not go through the straight
stages: `WallSolid2D.FromArc` makes their footprint (the ring sector between the faces), and their
requests carry the arc (`WallCreationRequest.CenterArc`, `ArcMidMm`), from which Revit makes the
wall on an `Arc`. A straight wall meets a curved one where their centre lines end at the same point;
a gap between straight walls that ends at a curved wall's end is not reported as an unmarked gap.
Openings are matched to straight walls only for now.

## Thickness assignment

After bridging, every centre line gets the thickness of the closest overlapping parallel wall
centre line (within 1 mm, ties prefer the thicker wall). A centre line that matches no wall gets
`CenterLinePipeline.DefaultThicknessMm` (200 mm).

## Simulation output

`DxfSimulationWriter` (`Plan2BIM.Sources.Dxf`) writes the analysed drawing as DXF (`DxfDrawingWriter`)
and adds these layers; the console and the desktop app write it after `AnalyzeDrawing`:

| Layer | Contents |
|-------|----------|
| `WALL-CENTERLINE` | Final centre lines |
| `WALL-SOLID` | Closed wall footprints |
| `COLUMN-SIM` | Column sections |
