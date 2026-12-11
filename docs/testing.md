# Testing

## Test projects

| Project | Scope | Needs Revit |
|---------|-------|-------------|
| `Plan2BIM.Tests` | Geometry, DXF reading, models, rules, services, pipeline, building API (in-memory host) | No |
| `Plan2BIM.Revit.Tests` | Unit conversion, create-argument mapping, level/type planners, family search and naming, adapter smoke tests | No (optional) |

`Plan2BIM.Revit.Tests/Integration` contains tests that need an open Revit document; they are
marked `Skip` and serve as templates for an add-in-hosted test runner.

## Running

```bash
dotnet test Plan2BIM.Tests
dotnet test Plan2BIM.Revit.Tests

# Compile the adapter tests against the real Revit API as well
dotnet test Plan2BIM.Revit.Tests -p:RevitApiDir="C:\Program Files\Autodesk\Revit 2025"
```

Sample drawings used by the tests are in `Samples/`. `DwgReadingTests` reads the template saved as
DWG in AutoCAD (`Samples/Plan2BIM-Template.dwg`) and checks that walls, openings, floors and
levels read exactly as from the DXF: save both again after editing the template.
The tests read files with the DXF and DWG sources, as the add-in does: `TestDrawingSources` sets
`DrawingReader.Default` in a module initializer, and its extension methods let a test build a
drawing with netDxf and pass the `DxfDocument` to a reader (it goes through `DxfDrawingSource`).
`DrawingReaderTests` checks the path checks and the choice of source; `PlanCoordinatesTests`
checks that entities drawn from below are read where they appear; `DwgReadingTests` also checks
that the DWG keeps AutoCAD's handles and how `ObjectCoordinates` turns a point into the world.
`DrawingPlacementTests` reads the same DWG turned and moved, as a linked DWG placed in Revit, and
checks that everything is found moved the same way; `LinkedDrawingPlacementTests` (Revit tests)
checks how a link transform becomes that placement.
`LayerMapTests` checks the layer map rules and file, and reads the template saved on other layer
names (`A-WALL-20`, `S-COLS`, …): without the map it is empty, with it it reads like the template.
Both drawings are saved by netDxf, which drops the door blocks' link to their dynamic definition,
so the baseline is the template saved the same way.
`Samples/Plan2BIM-LayerMapSample.dwg/.dxf` is the template saved in AutoCAD on other layer names
(`duvar-15`, `gypsumboard`, `dis_duvar`), and `Samples/LayerMap.txt` the map file that reads them;
the test reads the sample with that file and compares it with the template.

`Samples/SampleRooms.dxf` shows every layer and attribute of the import in one 12 × 8 m flat
(walls `WALL-20` / `WALL-10`, columns, `door`, `window` and `opening` blocks with `TYPE`, `HEIGHT`,
`SILL_HEIGHT`, a slab, room labels, a drawn finish and a `ROOM-SEPARATION` line); it is a good
first drawing to try in Revit. `scripts/SampleGenerator` writes it, and `SampleRoomsTests` checks
that it reads without a single issue:

```bash
dotnet run --project scripts/SampleGenerator -- Samples/SampleRooms.dxf
```

`Samples/Plan2BIM-Template.dxf` is the drawing template for users, drawn by hand in AutoCAD:
every layer the add-in reads, the four blocks, a legend on `NOTES`, and a small flat drawn by the
rules, with a bedroom bordered on `FLOOR-ZONE`, a bathroom with a sloped shower, two marble-clad
bases and an entrance ramp.
`TemplateTests` checks the layers, the block attributes, that the flat reads without errors and
the bases (`RaisedFloorTests` covers the rule); `FloorZoneTests` checks its zones.
After editing it in AutoCAD, save it back as DXF and run the tests.

## What is covered

- Every geometry stage of the [Centerline pipeline](pipeline.md), including inclined L/T junctions and openings.
- Column classification: circles, axis-aligned and rotated rectangles, freeform sections.
- Request factories and validators, the in-memory host and DI registrations.
- The Revit decisions that do not need the API: unit conversion, argument mapping, level and type
  selection, round family search order and freeform family naming.

The Revit API calls themselves (wall/column creation, family building) are verified manually in
Revit.
