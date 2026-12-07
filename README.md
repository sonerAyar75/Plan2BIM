# Plan2BIM for Revit

Builds walls, columns, floors, doors, windows and openings in Autodesk Revit from 2D architectural DXF and DWG plans.

Plan2BIM (the successor of the deprecated DxfToRevit) reads wall face lines, column outlines and door, window and opening blocks from
layer-coded DXF and DWG drawings, computes wall
centre lines with correct L/T junctions, and creates native Revit walls and columns bound to levels,
with the doors, windows and openings hosted in the walls.
The geometry core is host-independent and fully unit-tested; the Revit add-in is a thin adapter.

Each drawing format is read by its own source (`Plan2BIM.Sources.Dxf`, `Plan2BIM.Sources.Dwg`) into the
core's own drawing model, so the core references no CAD library. Other formats, IFC for example,
can be added later in the same way, without changing the existing readers or the Revit adapter (see the architecture page).

## Features

- Reads DXF and DWG plans, from a file or linked into Revit (placed where the link stands).
- Walls from parallel face lines on `WALL-<cm>` layers (`WALL-20` = 200 mm, `WALL-12.5` too),
  straight and curved, with centre lines and L and T junctions worked out from the faces.
- Columns from closed polylines and circles on `COLUMN*` layers: rectangular (also rotated),
  circular (automatic round family, cylinder fallback) and freeform (generated level-bound families).
- Doors, windows and empty openings from rectangular dynamic blocks (`door`, `window`, `opening`):
  width from the block, depth from the host wall, heights from attributes, hinge and swing from a
  circle, Revit types mapped per `TYPE` code.
- Floors: slabs, screeds and finishes per storey, room finishes through Revit rooms, thresholds,
  floor zones, slab steps, raised and sloped floors, ramps.
- Layer mapping for drawings on another layer standard; drawing units measured from the wall layers.
- Checks before the import with an error list; the import can be kept or rolled back from the
  summary; default settings stored on the computer.
- Revit 2025 ribbon with light and dark theme icons.
- DXF simulation output (`WALL-CENTERLINE`, `WALL-SOLID`, `COLUMN-SIM`, `OPENING-SIM`) for checking results without Revit.

## Projects

| Project | Role |
|---------|------|
| `Plan2BIM.Core` | Geometry, the drawing model, models, layer rules, pipeline, host-independent building API; no CAD library |
| `Plan2BIM.Sources.Dxf` | Drawing source for DXF (netDxf), and the simulation DXF writer |
| `Plan2BIM.Sources.Dwg` | Drawing source for DWG (ACadSharp) |
| `Plan2BIM.Revit` | Revit adapter (API-free planners + Revit document context) |
| `Plan2BIM.Addin` | Revit 2025 add-in |
| `Plan2BIM.App` | Windows desktop tool: DXF or DWG → simulation DXF |
| `Plan2BIM.Console` | Command line tool: DXF or DWG → simulation DXF |
| `Plan2BIM.Tests`, `Plan2BIM.Revit.Tests` | xUnit tests |
| `scripts/IconGenerator` | Ribbon icon generator |

## Getting started

Requirements: .NET 8 SDK; Revit 2025 for the add-in.

```bash
# Tests
dotnet test Plan2BIM.Tests
dotnet test Plan2BIM.Revit.Tests

# Command line: writes <input>_centerline.dxf next to the input
dotnet run --project Plan2BIM.Console -- Samples/Sample.dxf

# Desktop tool
dotnet run --project Plan2BIM.App

# Revit add-in: builds and deploys to %APPDATA%\Autodesk\Revit\Addins\2025 (close Revit first)
dotnet build Plan2BIM.Addin
```

## Installer

An Inno Setup 7 installer for the Revit add-in is built with:

```powershell
./scripts/build-installer.ps1
```

Output: `installer/Output/Plan2BIM-<version>-Revit2025-Setup.exe`. It installs per user by
default (no administrator rights) or for all users. See [installation](docs/installation.md).

## Documentation

The full documentation (guides and API reference) is generated with Doxygen:

```powershell
./scripts/generate-docs.ps1 -Open
```

```bash
./scripts/generate-docs.sh
```

Output: `doxygen_out/html/index.html`. The guide pages are in [`docs/`](docs):
[architecture](docs/architecture.md), [pipeline](docs/pipeline.md), [columns](docs/columns.md),
[openings](docs/openings.md), [Revit add-in](docs/revit_addin.md), [installation](docs/installation.md), [testing](docs/testing.md),
[documentation](docs/documentation.md), [development history](docs/development_history.md) and
[release notes](docs/release_notes.md).

## Ribbon icons

The icons in `Plan2BIM.Addin/Resources` (including `Plan2BIM.ico` for the installer) are generated:

```bash
dotnet run --project scripts/IconGenerator -- Plan2BIM.Addin/Resources
```

## License

Plan2BIM is released under the [MIT License](LICENSE.txt). Third-party components and their
licenses are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
