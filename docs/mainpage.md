# Plan2BIM for Revit

**Plan2BIM** (the successor of the deprecated DxfToRevit) turns 2D architectural DXF and DWG plans into Autodesk Revit walls, columns, floors, doors, windows and openings.
It reads wall face lines and column outlines from layer-coded DXF and DWG drawings, computes wall
centre lines with correct L/T junctions, and creates native Revit elements bound to levels.

Each drawing format is read by its own source (DXF with netDxf, DWG with ACadSharp) into the
core's own drawing model, so the core references no CAD library. Other formats, IFC for example,
can be added later in the same way, without changing the existing readers or the Revit adapter (see [Architecture](architecture.md)).

## Documentation map

| Page | Contents |
|------|----------|
| [User guide](user_guide.md) | For users: preparing the drawing in AutoCAD, importing into Revit, the type map file, the summary |
| [Architecture](architecture.md) | Projects, layers, dependencies and the main types |
| [Centerline pipeline](pipeline.md) | The DXF → centre line → footprint algorithm, stage by stage |
| [Columns](columns.md) | How column sections are classified and created in Revit |
| [Openings](openings.md) | Doors, windows and empty openings: DXF markers, wall matching, type mapping |
| [Floors](floors.md) | Slabs and floor finishes: layer names, storey build-up, screed, checks |
| [Revit add-in](revit_addin.md) | Ribbon commands, import settings, transactions, deployment |
| [Import modules](import_modules.md) | How each kind of element is an import module, and how to add one (floors, rooms, ...) |
| [Installer](installation.md) | Building and using the Inno Setup installer |
| [Release notes](release_notes.md) | What changed in each version, and upgrading from DxfToRevit
| [Testing](testing.md) | Test projects and how to run them |
| [Generating the documentation](documentation.md) | How this documentation is generated |
| [Development history](development_history.md) | Development stages, the requirement behind each class and its key methods |

The API reference (namespaces, classes, members) is available from the navigation tree.

## Features

- Wall detection from parallel face lines on `WALL-<cm>` layers (`WALL-20` = 200 mm).
- Centerlines between overlapping faces, with gaps bridged where only one side is open.
- L and T junctions with angle- and thickness-aware extension limits.
- Thickness-aware collinear merge (walls of different thickness on one axis stay separate).
- Columns from closed polylines and circles on `COLUMN*` layers:
  rectangular (also rotated), circular and freeform sections.
- Revit add-in: Basic Walls and column family instances bound to a base level and either a
  top level or an unconnected height; freeform columns as generated, level-bound families.
- DXF simulation output for checking the result in any CAD viewer before importing.

## Solution

| Project | Role |
|---------|------|
| `Plan2BIM.Core` | Geometry, the drawing model, models, layer rules, pipeline, host-independent building API; no CAD library |
| `Plan2BIM.Sources.Dxf` | Drawing source for DXF (netDxf), and the simulation DXF writer |
| `Plan2BIM.Sources.Dwg` | Drawing source for DWG (ACadSharp) |
| `Plan2BIM.Revit` | Revit adapter: API-free create planners plus the Revit document context |
| `Plan2BIM.Addin` | Revit 2025 add-in (ribbon, settings dialog, import command) |
| `Plan2BIM.App` | Windows desktop tool: DXF or DWG → simulation DXF |
| `Plan2BIM.Console` | Command line tool: DXF or DWG → simulation DXF |
| `Plan2BIM.Tests` | Core unit tests (xUnit) |
| `Plan2BIM.Revit.Tests` | Adapter tests (mapping, planners, smoke, skipped integration tests) |
| `scripts/IconGenerator` | Generates the light/dark ribbon icons |
| `scripts/SampleGenerator` | Writes `Samples/SampleRooms.dxf`, a sample flat with every layer and attribute |

## Quick start

```bash
# Build and run all tests
dotnet test Plan2BIM.Tests
dotnet test Plan2BIM.Revit.Tests

# Simulation DXF from the command line (writes <input>_centerline.dxf)
dotnet run --project Plan2BIM.Console -- Samples/Sample.dxf

# Build and deploy the Revit add-in (Revit must be closed)
dotnet build Plan2BIM.Addin
```

## Conventions

| Item | Convention |
|------|------------|
| Units | Drawings in any unit are scaled to millimetres when read (the unit is measured from the wall layers); Revit values are converted to feet (1 ft = 304.8 mm) at the adapter boundary |
| Wall layers | `WALL` or `WALL-*`; `WALL-<n>` encodes the thickness as n × 10 mm |
| Column layers | `COLUMN`, `COLUMNS` or `COLUMN-*` |
| Tolerances | Points/collinearity 1 mm, parallelism 0.1° (`GeometryTolerance`) |
