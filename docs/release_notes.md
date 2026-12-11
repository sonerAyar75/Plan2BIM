# Release notes

Plan2BIM follows [Semantic Versioning](https://semver.org): the major number changes when an
upgrade is not a drop-in replacement, the minor number for new features, the patch number for
fixes. The version is set in one place, `<Version>` in `Directory.Build.props` (see
[Installer](installation.md)). Each release is tagged `v<version>` in the repository.

## Unreleased

### Fixed

- Floor types no longer stack template names from import to import
  (`CARPET 20 mm (LAMINATE 10 mm (Generic 150mm))`): a floor type the import made is not used
  as a template; the type it was made from is. Types left by earlier imports can be removed with
  *Purge Unused*.
- The Load and Save dialogs of the layer map and the opening type map open in the Plan2BIM
  settings folder; saving the layer map suggests `LayerMap.txt`.
- The floor type lists of the floor settings no longer offer the floor types earlier imports made.

## 3.0.0 - Plan2BIM

The first release under the name Plan2BIM. It continues DxfToRevit 2.1.0 in the same repository,
which was renamed from `DxfToRevit` to `Plan2BIM`. The stages behind each item are described in
[Development history](development_history.md) (Stages 17 to 37).

### Upgrading from DxfToRevit

- Plan2BIM is a separate product: it has its own add-in ids, installer AppId and install folder,
  so it does not upgrade or remove DxfToRevit. Uninstall DxfToRevit if both should not appear on
  the ribbon. DxfToRevit is deprecated; 2.1.0 remains its last release.
- The ribbon button is now *Import DXF/DWG*, on the *Plan Import* panel.
- Settings are not carried over from DxfToRevit. The default settings of Plan2BIM are stored in
  `UserDefaults.json` in the `Plan2BIM` folder of the application data (`%APPDATA%`).

### New

- **DWG input** next to DXF, read directly with ACadSharp.
- **Linked drawings:** a DXF or DWG linked into Revit is imported where it stands in the model,
  turned and moved with the link.
- **Floors:** slabs, screeds and finishes per storey; floor types created from a template type per
  finish code; levels at the slab top and walls standing on the slab.
- **Room finishes:** a finish label in a room gives the whole room its finish, through Revit
  rooms; thresholds as floors of their own; level marks for deliberate level changes.
- **Floor zones, slab steps, raised floors, sloped showers and ramps**, all decided by the drawing.
- **Curved walls** from concentric arcs and circles; straight polyline segments as wall lines.
- **Layer mapping:** drawings on another layer standard are read through a *Read As* choice per
  layer or a layer map file, without renaming layers in the drawing.
- **Drawing units:** the unit is measured from the wall layers, taken from the file or chosen; plans
  drawn in centimetres are imported at the right size.
- **Checks before the import:** each page reports its state, an error list links to the problems,
  and an error disables *Import*.
- **Keep or Back:** the import runs as one group of transactions; the summary keeps it or rolls it
  back and returns to the settings.
- **Default settings:** the Settings command edits the defaults of every import; *Save as defaults*
  in the import stores the current choices.

### Changed

- The settings dialog has one page per kind of element, with lengths in the project units (metric
  or imperial).
- Every kind of element is an import module; the core reads its own drawing model and references
  no CAD library (see [Architecture](architecture.md)).
- Wall layers accept decimal thicknesses (`WALL-12.5`).
- Layers that are switched off or frozen are not read.

### Fixed

- Existing curved walls are recognised, so they are skipped rather than imported twice.
- A wall meeting the join of a straight and a curved wall no longer overlaps them.
- An arc or circle drawn from below is no longer mirrored.

## 2.1.0 and earlier - DxfToRevit

Released under the name DxfToRevit: walls, columns, doors, windows and empty openings from DXF,
the installer, batch writing and the import of selected categories. See [Development history](development_history.md)
(Stages 0 to 16).
