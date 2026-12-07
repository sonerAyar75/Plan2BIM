# Plan2BIM for Revit

**From a 2D DXF or DWG plan to a Revit model in minutes: walls, columns, doors, windows, slabs and floor finishes.**

[![Latest release](https://img.shields.io/github/v/release/sonerAyar75/Plan2BIM)](https://github.com/sonerAyar75/Plan2BIM/releases/latest)
[![Revit 2025](https://img.shields.io/badge/Revit-2025-blue)](docs/installation.md)
[![License: MIT](https://img.shields.io/badge/license-MIT-green)](LICENSE.txt)

<!-- Demo: a short GIF or video, the plan in AutoCAD, Import DXF/DWG, the model in 3D.
     Put it in docs/images/ and show it here, for example:
     ![Plan2BIM: from a DWG plan to a Revit model](docs/images/demo.gif) -->

Drawing a plan in AutoCAD is fast; modelling it again in Revit by hand is slow. Plan2BIM reads
your plan and builds the Revit model from it: native walls, columns, doors, windows, slabs, floor
finishes and rooms, on the levels you choose, ready to work on.

## Why Plan2BIM

- **Hours of modelling in one import.** A storey becomes a Revit model in one step, and you see
  the result before you keep it: **Keep** finishes, **Back** undoes the whole import.
- **Native Revit elements.** Walls, columns, floors, doors and windows are ordinary Revit
  elements and types, bound to your levels, with the doors and windows hosted in their walls.
- **It never guesses.** An element is created only when the drawing follows the rules; everything
  else is listed with its drawing coordinates, and the settings are checked before you import.
- **Works with your drawings.** Reads DWG and DXF directly, from a file or linked into Revit;
  drawings on your own layer names are mapped in the settings, without renaming them in AutoCAD.
- **Updated drawings.** Import a revised plan again: elements already in the model are skipped.
- **Free and open source** under the MIT license.

## What it builds

| In the drawing | In Revit |
|----------------|----------|
| Parallel face lines on `WALL-20`, `WALL-12.5`, ... | Walls of that thickness, straight or curved, with clean L and T junctions |
| Closed outlines and circles on `COLUMN` | Rectangular, circular and freeform columns |
| `door`, `window` and `opening` blocks | Doors, windows and openings in their walls, with width, height, sill, hinge side and swing; a Revit type per `TYPE` code |
| Outlines on `FLOOR-STRUCTURAL-15` | Structural slabs, with slab steps |
| Outlines and room labels on `FLOOR-FINISH-CARPET-2` | Floor finishes with their screed, room by room, with the room names and finishes filled in |
| Zones, level marks, sloped areas, ramps | Bordered finishes, raised and lowered floors, showers falling to a drain, ramps, door thresholds |

## Try it in five minutes

1. Download `Plan2BIM-<version>-Revit2025-Setup.exe` from the
   [latest release](https://github.com/sonerAyar75/Plan2BIM/releases/latest) and run it
   (no administrator rights needed; see [installation](docs/installation.md)).
2. Open a Revit 2025 project with a level, and the door and window families you want to use.
3. Download [`SampleRooms.dxf`](Samples/SampleRooms.dxf), a small flat drawn by the rules, from the
   [`Samples`](Samples) folder.
4. **Plan2BIM** tab → **Import DXF/DWG** → choose the sample.
5. Check the settings and the error list, click **Import**, and look at the model in 3D.
   **Keep** it, or **Back** to change a setting and import again.

## Your own drawings

Start from [`Plan2BIM-Template.dxf`](Samples/Plan2BIM-Template.dxf) in the `Samples` folder: it has every layer Plan2BIM reads, with a colour and a
description, and the `door`, `window`, `opening` and `level` blocks ready to insert. In short:

- **Walls**: draw both faces on `WALL-<thickness in cm>`.
- **Columns**: a closed outline or a circle on `COLUMN`.
- **Doors and windows**: the `door`, `window` and `opening` blocks, stretched to the opening,
  with a `TYPE` attribute.
- **Floors**: outlines on `FLOOR-STRUCTURAL-<cm>` and `FLOOR-FINISH-<code>-<cm>`, or a finish
  label in each room.
- **Any unit**: millimetres, centimetres and others are measured from the wall layers.

The [user guide](docs/user_guide.md) describes every rule and every setting, step by step.

## Documentation

| Page | For |
|------|-----|
| [User guide](docs/user_guide.md) | Preparing the drawing and importing it into Revit |
| [Installation](docs/installation.md) | Installing, updating and removing the add-in |
| [Floors](docs/floors.md), [Columns](docs/columns.md), [Openings](docs/openings.md) | The rules of each kind of element in detail |
| [Release notes](docs/release_notes.md) | What changed in each version |
| [Architecture](docs/architecture.md), [Development history](docs/development_history.md) | How Plan2BIM is built, and why |

Plan2BIM is the successor of DxfToRevit, which is no longer developed.

## For developers

Plan2BIM is written in C# on .NET 8. The geometry core is host-independent and unit-tested; the
Revit add-in is a thin adapter. Each drawing format is read by its own source into the core's own
drawing model, so the core references no CAD library, and another format can be added without
changing the existing readers or the Revit adapter.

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

Requirements: .NET 8 SDK; Revit 2025 for the add-in.

```bash
# Tests
dotnet test Plan2BIM.slnx

# Command line: writes <input>_centerline.dxf next to the input, for checking results without Revit
dotnet run --project Plan2BIM.Console -- Samples/Sample.dxf

# Desktop tool
dotnet run --project Plan2BIM.App

# Revit add-in: builds and deploys to %APPDATA%\Autodesk\Revit\Addins\2025 (close Revit first)
dotnet build Plan2BIM.Addin
```

The installer (Inno Setup 7) is built with `./scripts/build-installer.ps1` into
`installer/Output/Plan2BIM-<version>-Revit2025-Setup.exe`.

The full documentation, with the API reference, is generated with Doxygen:
`./scripts/generate-docs.ps1 -Open` (or `./scripts/generate-docs.sh`), into
`doxygen_out/html/index.html`. See [documentation](docs/documentation.md) and [testing](docs/testing.md).

The ribbon icons in `Plan2BIM.Addin/Resources` (and `Plan2BIM.ico` for the installer) are
generated with `dotnet run --project scripts/IconGenerator -- Plan2BIM.Addin/Resources`.

## License

Plan2BIM is released under the [MIT License](LICENSE.txt). Third-party components and their
licenses are listed in [THIRD-PARTY-NOTICES.txt](THIRD-PARTY-NOTICES.txt).
