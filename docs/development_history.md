# Development history

How Plan2BIM grew from a wall centre line tool into a DXF → Revit importer for walls, columns,
doors, windows and openings: which requirement started each stage, which classes were written to
meet it, and what their important methods do. The first part is a summary; the second part gives
the details; the third part is a class reference grouped by the need each class serves.

**Goal of the program:** remove the work of redrawing an AutoCAD plan in Revit. Drawing is faster
in AutoCAD, so the user prepares the plan there (wall layers, column layers, opening blocks) and
Plan2BIM builds the Revit model from it.

---

**Contents**

- [Part 1 - Summary](#part-1---summary)
  - [Stages at a glance](#stages-at-a-glance)
  - [Classes by need (short)](#classes-by-need-short)
- [Part 2 - Details by stage](#part-2---details-by-stage)
  - [Stage 0 - Baseline: walls from DXF lines](#stage-0---baseline-walls-from-dxf-lines)
  - [Stage 1 - Review and fixes](#stage-1---review-and-fixes)
  - [Stage 2 - Ribbon icons](#stage-2---ribbon-icons)
  - [Stage 3 - Columns bound to levels](#stage-3---columns-bound-to-levels)
  - [Stage 4 - Circular columns](#stage-4---circular-columns)
  - [Stage 5 - Rotated rectangular columns](#stage-5---rotated-rectangular-columns)
  - [Stage 6 - Freeform columns](#stage-6---freeform-columns)
  - [Stage 7 - Cleanup and documentation](#stage-7---cleanup-and-documentation)
  - [Stage 8 - Installer and release](#stage-8---installer-and-release)
  - [Stage 9 - Doors, windows and empty openings](#stage-9---doors-windows-and-empty-openings)
  - [Stage 10 - DXF first, then mapping](#stage-10---dxf-first-then-mapping)
  - [Stage 11 - Door orientation](#stage-11---door-orientation)
  - [Stage 12 - Batch writing (unit of work)](#stage-12---batch-writing-unit-of-work)
  - [Stage 13 - Window orientation and leaf layouts](#stage-13---window-orientation-and-leaf-layouts)
  - [Stage 14 - One circle per door or window](#stage-14---one-circle-per-door-or-window)
  - [Stage 15 - Warning when a drawing is imported over itself](#stage-15---warning-when-a-drawing-is-imported-over-itself)
  - [Stage 16 - Choosing what to import, skipping what exists](#stage-16---choosing-what-to-import-skipping-what-exists)
  - [Stage 17 - Import modules](#stage-17---import-modules)
  - [Stage 18 - Folders by feature, one type per file](#stage-18---folders-by-feature-one-type-per-file)
  - [Stage 19 - One Revit writer per kind of element](#stage-19---one-revit-writer-per-kind-of-element)
  - [Stage 20 - Drawing input for modules, layer rules as data](#stage-20---drawing-input-for-modules-layer-rules-as-data)
  - [Stage 21 - Settings by module, no global preferences](#stage-21---settings-by-module-no-global-preferences)
  - [Stage 22 - Floors: reading slabs and finishes](#stage-22---floors-reading-slabs-and-finishes)
  - [Stage 23 - Floors in Revit](#stage-23---floors-in-revit)
  - [Stage 24 - Settings dialog with pages](#stage-24---settings-dialog-with-pages)
  - [Stage 25 - Compact pages, opening types on the page](#stage-25---compact-pages-opening-types-on-the-page)
  - [Stage 26 - Heights in the order of the site](#stage-26---heights-in-the-order-of-the-site)
  - [Stage 27 - Room finishes and thresholds](#stage-27---room-finishes-and-thresholds)
  - [Stage 28 - Floor zones, slab steps, raised and sloped floors, ramps](#stage-28---floor-zones-slab-steps-raised-and-sloped-floors-ramps)
  - [Stage 29 - Curved walls](#stage-29---curved-walls)
  - [Stage 30 - DWG input next to DXF](#stage-30---dwg-input-next-to-dxf)
  - [Stage 31 - Rename to Plan2BIM](#stage-31---rename-to-plan2bim)
  - [Stage 32 - Linked DWG](#stage-32---linked-dwg)
  - [Stage 33 - Layer mapping](#stage-33---layer-mapping)
  - [Stage 34 - Drawing sources: a layered core with inverted dependencies](#stage-34---drawing-sources-a-layered-core-with-inverted-dependencies)
  - [Stage 35 - Drawing units](#stage-35---drawing-units)
  - [Stage 36 - Checks before the import, default settings](#stage-36---checks-before-the-import-default-settings)
  - [Stage 37 - Documentation review and diagrams](#stage-37---documentation-review-and-diagrams)
  - [Stage 38 - Floor import split into creators](#stage-38---floor-import-split-into-creators)
  - [Stage 39 - Floor type templates no longer stack](#stage-39---floor-type-templates-no-longer-stack)
  - [Stage 40 - Unused class removed](#stage-40---unused-class-removed)
  - [Stage 41 - Unused methods removed](#stage-41---unused-methods-removed)
  - [Stage 42 - Floor type lists without the types the import made](#stage-42---floor-type-lists-without-the-types-the-import-made)
  - [Stage 43 - Guide pages that read well on GitHub](#stage-43---guide-pages-that-read-well-on-github)
- [Part 3 - Class reference by need](#part-3---class-reference-by-need)
  - [Reading the drawing](#reading-the-drawing)
  - [Layer rules and classification](#layer-rules-and-classification)
  - [Wall geometry](#wall-geometry)
  - [Openings (Core)](#openings-core)
  - [Pipeline and simulation](#pipeline-and-simulation)
  - [Host-independent building API](#host-independent-building-api)
  - [Revit decisions without the API (unit-tested)](#revit-decisions-without-the-api-unit-tested)
  - [Writing to Revit](#writing-to-revit)
  - [User interface (add-in)](#user-interface-add-in)


# Part 1 - Summary

## Stages at a glance

| # | Requirement | Result | Main classes |
|---|-------------|--------|--------------|
| 0 | Turn wall lines of a DXF into Revit walls | Centerline pipeline, host-independent building API, Revit adapter, desktop and console tools | `CenterLinePipeline`, `WallFacePairFinder`, `OpenSideCenterLineBridger`, `WallCenterLineJunctionProcessor`, `BuildingModelService`, `RevitApiDocumentContext` |
| 1 | Review the program and fix what is wrong | No file written during a Revit import, structural flag honoured, walls of different thickness kept apart, DXF read once, one wall layer rule | `CenterLinePipeline.Analyze`, `CollinearCenterLineMerger.Merge(lines, thicknesses)`, `WallLayerRule` |
| 2 | Revit-like ribbon icons for light and dark themes, gear icon for settings | Generated vector icon sets | `scripts/IconGenerator`, `Plan2BIMApplication` |
| 3 | Columns must be bound to levels like walls (they were always unconnected) | Top level / unconnected height for columns | `RevitColumnPlacement`, `ElementPlacement` |
| 4 | Circular columns without a round family were squared or skipped | Automatic round family (loaded or from the library), cylinder DirectShape fallback, four modes in the dialog | `ColumnTypeKeys`, `RoundColumnFamilyLocator`, `LibraryFileSearch`, `RevitElementResolver.ResolveColumnSymbol` |
| 5 | Rotated rectangular columns came in as freeform shapes | Real rectangular family, true sizes, rotated to the DXF angle | `PolygonMetrics2D.TryGetOrientedRectangle`, `ColumnCreationRequest.RotationRadians` |
| 6 | Freeform (amorphous) columns: Columns category, then level-bound | Columns-category DirectShape, then a generated column family per section shape | `RevitFreeformColumnFamilyBuilder`, `FreeformColumnFamilyNaming` |
| 7 | Remove leftovers, document everything in English, Doxygen | Dead code removed, XML docs on every type and member, Doxygen site with guide pages, 0 warnings | `docs/*.md`, `Doxyfile`, `scripts/generate-docs.*` |
| 8 | Installer | Inno Setup 7 script, version 2.0.0, MIT licence and third-party notices | `installer/Plan2BIM.iss`, `scripts/build-installer.ps1` |
| 9 | Doors, windows and empty openings must not be misread | Rectangular dynamic block markers, wall matching, attributes, swing from a hinge circle, type map, Revit creation | `OpeningReader`, `OpeningInterpreter`, `OpeningWallMatcher`, `OpeningTypeMap`, `RevitOpeningCreator` |
| 10 | Load the DXF first, then map its opening codes to Revit families | DXF-first import flow; the type map editor lists the codes found in the drawing | `OpeningCodeSummary`, `OpeningTypeMapRows`, `OpeningTypeMapForm` |
| 11 | Doors came in mirrored in both directions | Door orientation conventions corrected (verified in Revit 2025) | `OpeningOrientationPlanner` |
| 12 | The import drew elements one by one and was slow | Compute first, then write everything in one batch transaction (unit of work) | `RevitImportBatch`, `RevitChangeScope`, `RevitBatchFailureHandler` |
| 13 | Windows came in facing a random side; double, sliding and multi-panel variants | Windows read hinge circles like doors; the circles' count and position give the leaf layout; separate window convention | `OpeningLeafLayout`, `OpeningHanding`, `OpeningOrientationConvention` |
| 14 | Circle count duplicated what the `TYPE` family already says | One circle per door or window: swing side and hinge end only | `OpeningInterpreter`, `OpeningHanding` |
| 15 | Importing the same drawing twice gave no message | Revit's overlap warnings are collected and shown first in the summary | `RevitWarningLog`, `RevitBatchResult` |
| 16 | Adding elements to an imported drawing meant importing everything again | Category check boxes; elements already in the model are skipped and host the new doors and windows | `ExistingElementMatcher`, `RevitExistingElementReader`, `ImportSelectionPreferences` |
| 17 | Floors, rooms and roofs are next; every element type was wired in by hand | Every kind of element is an import module run by a coordinator | `IImportModule`, `ImportCoordinator`, `ImportModuleCatalog` |
| 18 | Mixed folder conventions, several types per file, outdated names | Folders and namespaces by feature, one type per file, sorted usings | (structure only) |
| 19 | One Revit class created every element and another resolved every type | A facade over one writer and one type resolver per kind of element; batch participants | `RevitWallWriter`, `RevitColumnWriter`, `RevitOpeningWriter`, `IRevitBatchParticipant` |
| 20 | New modules had to extend the analysis result; wall and column layer names were fixed in code | Modules get the drawing (document + analysis); layer rules are data | `AnalyzedDrawing`, `LayerRules`, `WallLayerRule`, `ColumnLayerRule` |
| 21 | The settings dialog drew every module; choices were global static state | Settings sections per module (Composite); one session settings object; choice → option rules in the core, tested | `IImportSettingsSection`, `ImportSettings`, `ColumnImportSettings` |
| 22 | Import floors: slab, screed and finish per room | Slabs and finishes on their own layers, one build-up depth per storey | `FloorReader`, `FloorInterpreter`, `FloorBuildUpCalculator` |
| 23 | Create the floors in Revit with matching types | A floor module; floor types made from a template type per finish code | `FloorImportModule`, `RevitFloorWriter`, `RevitFloorTypeResolver` |
| 24 | The dialog grew taller than the screen | One page per kind of element in a resizable frame | `PagedSettingsForm`, `ImportSettingsPage`, `SettingsNavigationButton` |
| 25 | Pages wider than their content; door and window types in a separate dialog | Compact pages; the type table on the Openings page | `OpeningTypeMapEditor` |
| 26 | Heights did not follow the order of the site | Level at the slab top, walls on the slab, screed and finish between the walls | `FloorBuildUpCalculator`, `WallImportOptions`, `RevitFloorDepth` |
| 27 | The finish of a room should come from the room itself | Finish labels in Revit rooms, thresholds as floors of their own, level marks, openings below doors hidden | `RoomFinishMatcher`, `IRoomHost`, `RevitRoomHost`, `ThresholdPlanner` |
| 28 | Floors that one finish per room cannot describe | Floor zones, slab steps, raised floors, sloped showers and ramps; every line is a finished face | `FloorZonePlanner`, `SlabStepPlanner`, `RaisedFloorPlanner`, `FloorSlopePlanner`, `FloorRampPlanner` |
| 29 | Arcs, circles and polylines on wall layers were left out | Curved walls from concentric faces, in the wall module | `CurvedWallFinder` |
| 30 | Plans are saved as DWG | DWG read next to DXF with ACadSharp, through the document the readers already used | `DwgDocumentConverter`, `DwgReadingTests` |
| 31 | The name no longer described the product | Complete rename to Plan2BIM, a new product beside the deprecated DxfToRevit | (names only) |
| 32 | The plan is linked into Revit, not kept beside it | Linked DWG as a source module; the link gives the place, the file gives the content | `RevitLinkedDrawingReader`, `LinkedDrawingPlacement`, `LinkedDrawingUnits` |
| 33 | Drawings on another layer standard | Layer map applied to the drawing before the readers; Read As per layer, map files | `LayerMap`, `LayerMapRule`, `DrawingLayerMapping`, `LayerReport` |
| 34 | Every format or library change touched the core | Layered structure with inverted dependencies: a drawing model in the core, one source project per format, joined by the host | `PlanDrawing`, `IDrawingSource`, `DrawingReader`, `DxfDrawingSource`, `DwgDrawingSource` |
| 35 | Every drawing was taken to be in millimetres | The unit measured from the wall layers, declared or chosen; the drawing scaled to millimetres | `DrawingUnitResolver`, `DrawingUnitResolution`, `UnitSettingsSection` |
| 36 | Problems were found only after the import; settings and defaults were mixed | Live checks with an error list, a real import that can be undone with Back, default settings stored on the computer | `ProblemList`, `ChecklistStatus`, `UserDefaults`, `ImportSettings.LoadDefaults` |
| 37 | Comments and guides lagged behind the code; diagrams were plain text | Comments and guides reviewed and brought up to date; Graphviz graphs in the reference and in the guides | `Doxyfile`, `docs/*.md` |
| 38 | `FloorImportModule` had grown to a thousand lines doing every kind of floor | One creator class per kind of floor worked out while creating; the module plans and runs the steps | `RoomFinishCreator`, `FloorZoneCreator`, `RaisedFloorCreator`, `FloorSlopeCreator`, `FloorRampCreator`, `ThresholdCreator`, `FloorPartCreator` |
| 39 | Each import copied the floor types of the one before, stacking template names | The template of a type the import made is followed down to the type it was made from | `FloorTypeNaming.TemplateChain`, `RevitFloorTypeResolver` |
| 40 | A class from before the import modules was still in the core, used only by its own test | `BuildingExportFromDrawing` removed; the import modules do its work | `ImportCoordinator`, the import modules |
| 41 | Methods nothing called, or only their own tests, were left from earlier stages | Removed; the tests of the old paths moved to the paths in use | `WallCreationRequestFactory.FromWallSolids`, `WallModelManager.CreateFromFacePair` |
| 42 | The floor type lists offered every type the import had made | Those types are left out; a saved one is shown as the type it was made from | `FloorSettingsSection`, `FloorTypeNaming.TemplateChain` |
| 43 | The guide pages showed Doxygen commands and Graphviz source on GitHub | Plain Markdown that GitHub and Doxygen both read: links to the `.md` files, Mermaid diagrams, contents lists | `docs/*.md`, `docs/documentation.md` |

## Classes by need (short)

| Need | Classes |
|------|---------|
| Read the DXF | `DxfReader`, `PlanGeometryReader`, `ColumnReader`, `OpeningReader`, `DynamicBlockNameResolver` |
| Know what a layer means | `WallLayerRule`, `ColumnLayerRule`, `LineClassifier` |
| Find walls in lines | `WallFacePairFinder`, `WallModelManager`, `SegmentOverlapGeometry` |
| Make walls continuous and joined | `OpenSideCenterLineBridger`, `WallCenterLineJunctionProcessor`, `JunctionExtensionLimit`, `CollinearCenterLineMerger` |
| Wall shapes | `WallFootprintBuilder`, `WallSolid2D` |
| Column shapes | `PolygonMetrics2D`, `ColumnModel`, `ColumnCreationRequestFactory` |
| Openings | `OpeningDefinitionRegistry`, `OpeningRegionFilter`, `OpeningWallMatcher`, `OpeningInterpreter`, `UnmarkedGapReporter` |
| Run it all | `CenterLinePipeline` |
| Check without Revit | `DxfSimulationWriter`, `InMemoryBuildingModel` and the in-memory creators |
| Describe what to build, independent of Revit | `WallCreationRequest`, `ColumnCreationRequest`, `OpeningCreationRequest`, their factories and validators, `BuildingModelService` |
| Decide Revit details without the API (testable) | `LengthUnitConverter`, the `*CreateArgsMapper`s, `LevelMatchPlanner`, `WallTypeMatchPlanner`, `ColumnTypeMatchPlanner`, `OpeningOrientationPlanner`, `OpeningTypeKey` |
| Write to Revit | `RevitApiDocumentContext`, the writers and type resolvers of each feature, `RevitColumnPlacement`, `RevitFreeformColumnFamilyBuilder`, `RevitImportBatch` |
| User interface | `Plan2BIMApplication`, `ImportDxfCommand`, `ImportSettingsForm`, `OpeningTypeMapEditor`, the preferences classes |

---

# Part 2 - Details by stage

## Stage 0 - Baseline: walls from DXF lines

**Requirement.** The user draws both faces of every wall as `LINE`s on layers that encode the
thickness (`WALL-20` = 200 mm). Revit needs one centre line and a thickness per wall.

**Design.** Three layers, so the geometry can be developed and tested without Revit:

- `Plan2BIM.Core`: reading, rules, models, geometry, the pipeline and a host-independent
  building API (requests → validators → creator interfaces);
- `Plan2BIM.Revit`: the Revit adapter;
- `Plan2BIM.Addin`, `Plan2BIM.App`, `Plan2BIM.Console`: user entry points.

**Pipeline** (`CenterLinePipeline`):

1. `LineImportService.Import` extracts the lines (`PlanGeometryReader`) and classifies them
   (`LineClassifier` + `WallLayerRule.TryGetThicknessMm`).
2. `WallFacePairFinder.FindPairs` pairs parallel lines one thickness apart on the same layer.
   When one line has two possible partners, all candidates are rejected and reported as
   ambiguities rather than guessed.
3. `WallModelManager.CreateFromFacePair` trims both faces to their common stretch
   (`SegmentOverlapGeometry.TryCreate`) and puts the centre line midway.
4. `OpenSideCenterLineBridger.Bridge` closes centre line gaps where one face continues (niches,
   pockets): a gap is a real opening only when both faces stop.
5. `WallCenterLineJunctionProcessor.Process` extends ends to L and T junctions, limited by
   `JunctionExtensionLimit` so that unrelated walls are not joined.
6. `CollinearCenterLineMerger.Merge` joins collinear pieces separated by at most 5 mm.
7. `WallFootprintBuilder.Build` offsets each centre line by ±T/2 into a closed `WallSolid2D`.

**Building API.** `WallCreationRequestFactory.FromWallSolids` turns footprints into
`WallCreationRequest`s using the session policy (`ImportSessionOptions`: levels, height, wall
type per thickness). `BuildingModelService.CreateWalls` validates (`WallCreationValidator`) and
forwards to an `IWallCreator`: `InMemoryWallCreator` in tests, `RevitWallCreator` in Revit.

**Revit adapter.** `WallCreateArgsMapper.Map` converts millimetres to feet
(`LengthUnitConverter`); `RevitElementResolver.ResolveWallType` finds or duplicates a Basic Wall
type of the right thickness; `RevitApiDocumentContext.CreateBasicWall` calls `Wall.Create`.

## Stage 1 - Review and fixes

**Requirement.** "Review the program; do you have suggestions?" - then "apply them".

| Problem | Fix |
|---------|-----|
| A Revit import wrote `*_centerline.dxf` next to the DXF and failed in read-only folders | `CenterLinePipeline.Analyze(path)` computes without writing; only `Run` writes the simulation |
| The structural column option was ignored | `StructuralType.Column` when `IsStructural` is set |
| Collinear walls of different thickness were merged into one | `CollinearCenterLineMerger.Merge(lines, thicknesses)` merges only equal thicknesses |
| The DXF file was loaded three times | `LineImportService.Import(DxfDocument)` and `DxfSimulationWriter.Write(DxfDocument, ...)` reuse one document |
| Layer names such as `WALLS` or `WALLPAPER` counted as walls | `WallLayerRule.IsWallLayer` accepts only `WALL` and `WALL-*`, and is the single rule used everywhere |

## Stage 2 - Ribbon icons

**Requirement.** Revit-like icons, visible on light and dark themes; a gear for settings.

`scripts/IconGenerator` draws the icons from vectors into PNG sets for both themes;
`Plan2BIMApplication` creates the *Plan2BIM* tab and picks the set that matches the Revit theme.

## Stage 3 - Columns bound to levels

**Requirement.** "Walls work; do the same for columns - they are always unconnected."

The top level was passed down but Revit always got *Top Level = Base Level + offset*.
`RevitColumnPlacement.TryApplyHeight` now sets the base level and offset and either the top level
(Top Offset 0, so the column follows level changes) or the unconnected height. The placement data
is the same `ElementPlacement` that walls use.

## Stage 4 - Circular columns

**Requirement.** Without a round family, circular columns were squared or skipped.

- `ColumnTypeKeys` defines special keys that are not family names: `AutoRoundFamily` (let the
  host choose or load a round family) and `RoundDirectShape` (cylinder solid).
- `RevitElementResolver.ResolveColumnSymbol` with `AutoRoundFamily`: a loaded type with a
  diameter parameter (same diameter first); otherwise `RoundColumnFamilyLocator.Find` searches the
  add-in's `Resources/Families` folder and the Revit library (`LibraryFileSearch` prefers the
  English metric folder) and loads the family; otherwise `RevitApiDocumentContext` creates a
  cylindrical DirectShape and reports it as a note.
- `ColumnImportSettingsForm` offers four modes: circular family, round solids, squares, skip.

## Stage 5 - Rotated rectangular columns

**Requirement.** Rectangles drawn at an angle must be real rectangular columns.

`PolygonMetrics2D.TryGetOrientedRectangle` recognises a rectangle at any rotation (four corners
within 1° of 90°, opposite sides within 2 mm) and returns its true side lengths and an angle
normalised to (−45°, 45°], so vertex order and winding do not matter. `ColumnCreationRequestFactory`
stores the angle in the request; the Revit context places the column at the centroid and rotates
it about its vertical axis. Type names now show the true size (e.g. `300x600mm`).

## Stage 6 - Freeform columns

**Requirement.** Amorphous columns into the Columns category, then: "can't we make them families,
so they bind to levels?"

1. The extruded DirectShape got the Columns category when Revit allows it (Generic Model otherwise).
2. `RevitFreeformColumnFamilyBuilder.GetOrCreate` builds a family from `Metric Column.rft`: when
   the template has a locked extrusion, only its sketch is replaced (`SketchEditScope`), so the
   locks to the reference levels remain; otherwise a new extrusion is created and locked. The
   family is saved, loaded and placed like any other column, so it follows the levels.
3. `FreeformColumnFamilyNaming.FamilyName` derives the name from the shape only (not position,
   start vertex or winding), so identical columns share one family across imports.

## Stage 7 - Cleanup and documentation

**Requirement.** "Remove leftovers in all files; prepare advanced automatic documentation
(Doxygen); detailed English comments on all classes and methods; no Turkish words in files or tests."

Unused commands and helpers were deleted, duplicated logic merged, every public and internal type
and member received English XML documentation (`GenerateDocumentationFile` makes missing docs a
warning), and Doxygen builds the site from the code plus the guide pages in `docs/` with zero
warnings. The only non-English text left is data: the Turkish parameter names in
`RevitColumnParameterNames` and `RevitOpeningParameterNames`, used to match localised families.

## Stage 8 - Installer and release

**Requirement.** An Inno Setup 7 installer; then preparation for GitHub.

`installer/Plan2BIM.iss` installs the add-in for the current user (or all users) and shows the
MIT licence; `scripts/build-installer.ps1` builds with `DeployAddin=false` and compiles the
installer. The version (2.0.0) comes from `Directory.Build.props`. `LICENSE.txt` (MIT) and
`THIRD-PARTY-NOTICES.txt` were added and the repository was reduced to a single commit.

## Stage 9 - Doors, windows and empty openings

**Requirement.** "Openings must not be misinterpreted." The user marks each opening in AutoCAD
with a rectangular **dynamic block** named `door`, `window` or `opening`; the block's current
width is the opening width; depth comes from the wall; heights come from attributes in
centimetres (`TYPE`, `HEIGHT`, `SILL_HEIGHT`); a circle in a door block is the hinge; jamb lines
are ignored; `TYPE` codes are mapped to Revit types either by picking from a list or from a file.
The full design is in [Openings](openings.md).

**Kinds as data.** `OpeningDefinition` describes a kind (block and layer names, category,
creation mode, handing mode, default heights, id prefix); `OpeningDefinitionRegistry.CreateDefault`
defines door, window and opening. A future kind (for example a sliding door) is a new definition,
not a new class.

**Reading.** AutoCAD stores a stretched dynamic block as an anonymous block (`*U26`).
`DynamicBlockNameResolver.Resolve` follows the block record's `AcDbBlockRepBTag` link back to the
original name. `OpeningReader.ReadMarkers` then transforms the block's closed four-vertex
polyline to world coordinates (scale, mirror, rotation, position), takes the first circle as the
hinge and collects the attributes into an `OpeningMarker`.

**Pipeline changes.**

- `OpeningRegionFilter.RemoveLinesInside` drops lines that lie completely inside a marker
  (jambs, leaf lines) before face pairing.
- `OpenSideCenterLineBridger.Bridge(walls, pairs, openingOutlines, out openGaps)` also bridges a
  gap covered by a marker and extends wall ends that stop inside a marker to its far edge. Gaps
  left open are returned and `UnmarkedGapReporter.Report` warns about them (unless a column or a
  crossing wall fills the gap), so a forgotten door is noticed.
- `OpeningInterpreter.Interpret` runs on the final footprints: `OpeningWallMatcher.TryMatch`
  finds exactly one wall that is parallel to the marker and contains it (errors: no wall, several
  walls, outside the wall; warning: depth differs from the wall); `OpeningAttributeParser.Parse`
  converts the attributes (cm → mm, decimal comma accepted, defaults with warnings);
  the hinge circle gives `HingeEnd` (nearest end) and `SwingSide` (wall face); overlapping
  openings on one wall are rejected; ids are `D001`, `W001`, `O001`.
- Every problem is an `OpeningIssue` (error = not created, warning = created) shown in the summary.

**Building API.** `OpeningCreationRequestFactory.FromOpeningModels` resolves the Revit type with
`OpeningTypeMap.Resolve` (exact code, then `*`) and links each opening to its host wall request
id (`WallCreationRequestFactory.WallIdForIndex`). `BuildingModelService.CreateOpenings` runs
after the walls and receives the map *wall request id → created element id*.
`OpeningTypeMapFile` reads and writes `Category;Code;RevitType` files.

**Revit.** `OpeningCreateArgsMapper.Map` converts to feet; `RevitElementResolver.ResolveOpeningSymbol`
uses the mapped type as template, reuses a same-family type of the right size or duplicates and
resizes it (`<Family> - <w>x<h>mm`); `RevitApiDocumentContext.CreateOpening` places a hosted
family instance (sill height for windows) or cuts a rectangular wall opening (`NewOpening`).

## Stage 10 - DXF first, then mapping

**Requirement.** "The DXF must be loaded first so its openings are listed; then we can match them
with Revit families."

`ImportDxfCommand` now picks and analyses the DXF before the settings dialog.
`OpeningCodeSummary.Build` groups the openings by category and `TYPE` code with counts and sizes;
`OpeningTypeMapRows.Build` lists those codes first (with their mapped type) followed by the saved
rows that are not in the drawing; `OpeningTypeMapRows.Unmapped` finds codes with no type (neither
their own row nor `*`). `OpeningTypeMapForm` shows the rows with a right-click type picker grouped
by family, marks unloaded types in red, shows the `*` fallback as a hint and asks before
continuing with unmapped codes. When the default heights are changed, the DXF is analysed again.

## Stage 11 - Door orientation

**Requirement.** "Door opening directions are reversed in both X and Y."

`OpeningOrientationPlanner` compares a placed door's facing and hand orientation with the swing
derived from the marker. Both conventions were assumed the wrong way round; verified in Revit 2025,
the facing points to the swing side and the hand points towards the hinge
(`FacingPointsToSwingSide = true`, `HandPointsToHinge = true`). Both stay configurable for family
libraries with other conventions.

## Stage 12 - Batch writing (unit of work)

**Requirement.** "Elements appear on screen one by one. Wouldn't it be faster to buffer all
computed objects and write them when all calculations are done? Apply the professional pattern."

All objects were already computed before writing; the slowness came from committing one Revit
transaction per element, which regenerates the model and redraws the view each time. The fix is a
*unit of work*:

- `RevitApiDocumentContext.BeginBatch` opens one `RevitImportBatch` transaction.
- `RevitChangeScope.Start` writes each element (and each new type) in a `SubTransaction` when a
  batch is open, or in its own `Transaction` otherwise; a failing element still rolls back alone.
- `RevitImportBatch.Regenerate` runs once after the walls, so columns join and openings find hosts.
- Door flips are collected and applied together with two regenerations in total.
- `RevitImportBatch.Commit` commits once. `RevitBatchFailureHandler` suppresses warnings and
  deletes elements that cause errors; `ImportDxfCommand` turns those into failures with Revit's
  reason. The import is one undo step.

## Stage 13 - Window orientation and leaf layouts

**Requirement.** Doors work in tests and with a real DXF; next, windows. Windows had no
orientation at all, so Revit placed them facing a random side. Doors and windows also come in many
variants (double, sliding, multiple, sliding window): should they be separate blocks?

**Decision.** No new blocks. The variant is already chosen by `TYPE` → Revit family; the DXF only
has to say what the family cannot know: the side and, for a single leaf, the hinge end. The user
adds a hinge circle to the window block as in the door block.

- `OpeningReader` keeps every circle of the block (`OpeningMarker.HingePoints`).
- `OpeningDefinitionRegistry`: windows are `Hinged` like doors.
- `OpeningInterpreter.DeriveHanding` classifies the circles by wall face and by position (end zone
  = one third of the width, `HingeEndZoneFraction`): one end → `SingleHinged` (side + hinge end),
  both ends → `DoubleHinged` (side only), middle only → `SideOnly`, no circle → no orientation
  and a warning (the earlier fallback to the insertion point was dropped). Circles on both faces:
  the majority wins, with a warning.
- `OpeningHanding` became a record with `Layout`, an optional `HingeEnd` and `SwingSide`, built
  with `Single`, `Double` and `SideOnly`.
- `OpeningOrientationPlanner` holds one `OpeningOrientationConvention` per category: doors keep the
  verified convention; windows default to facing away from the swing side (exterior, sashes open
  inwards), to be verified in Revit. The hand is only flipped for a single leaf.
- The user switches the circles with named visibility states (`single`, `double`, `sliding`) in
  one block. A test DXF showed that AutoCAD marks the circles hidden by the current state as
  invisible (group code 60) in the block definition, also in the base block for the default state,
  so `OpeningReader` only keeps visible circles. The state name is not read: netDxf does not
  parse the dynamic block parameters, and the visible circles already carry the same information.
- Revit test with the corrected block: every window opened to the wrong side, so
  `StandardWindow` was changed to facing towards the swing side, the same as doors.

## Stage 14 - One circle per door or window

**Requirement.** Blocks carry a `TYPE` code so that the drawing groups its doors and windows into
types, and every type is mapped to a Revit family (door type 1 → family A, door type 2 →
family B). The family already knows whether it is single, double or sliding, so reading the leaf
layout from the number and position of circles duplicated that information.

**Decision.** One circle per door or window, only for what the family cannot know.

- `OpeningInterpreter.DeriveHanding` expects exactly one visible circle: its wall face is the swing
  side, the half of the opening it lies in is the hinge end. A circle in the middle gives the side
  only; no circle, more than one, or a circle on the wall axis gives no orientation. Each case is a
  `MissingHinge` warning.
- `OpeningLeafLayout` and `OpeningInterpreter.HingeEndZoneFraction` were removed; `OpeningHanding`
  became `OpeningHanding(HingeEnd?, SwingSide)`.
- For a symmetric double or sliding family the hand flip only mirrors it, which does no harm; for an
  asymmetric family it chooses the side, as wanted.

## Stage 15 - Warning when a drawing is imported over itself

**Requirement.** Importing the same drawing again at the same place created a second set of walls,
columns, doors and windows without any message.

**Cause.** Revit does detect it ("Highlighted walls overlap", "There are identical instances in the
same place"), but `RevitBatchFailureHandler` deleted every warning so that Revit would not show a
dialog per element.

**Decision.** Use Revit's own detection instead of a geometric check of our own.

- `RevitBatchFailureHandler` records each warning in a `RevitWarningLog` (API-free, tested) before
  deleting it. Overlap warnings (`WallsOverlap`, `DuplicateInstances`, `FloorsOverlap`,
  `OverlappingElementsTest`) are of kind `RevitWarningKind.Overlap`.
- `RevitBatchResult.Warnings` carries the groups (text, count, elements); `HasOverlaps` tells whether
  there is an overlap.
- The summary title says *elements overlap existing elements*; the overlaps come first with a note
  that one Undo removes the whole import, and other Revit warnings are listed at the end.
- A check before writing (asking whether to continue) is possible later; since the import is one
  undo step, the warning after the import was enough for now.

## Stage 16 - Choosing what to import, skipping what exists

**Requirement.** When doors, windows or other elements are added to a drawing that was already
imported, the user should not have to import the whole drawing again (which duplicated every
element) and should be able to choose what is imported.

**Decision.** Category check boxes instead of a list of single elements, and a geometric check
against the model instead of marking imported elements, so that elements drawn or changed by hand
in Revit are recognised too.

- The settings dialog has an **Import** group: *Walls*, *Columns*, *Doors*, *Windows*, *Empty
  openings* with their counts in the DXF (`ImportCounts`), and *Skip elements that already exist
  in the model* (`ImportSelectionPreferences`, remembered for the session).
- `RevitExistingElementReader` reads the walls, columns, doors, windows and wall openings of the
  model into an API-free `ExistingElements` snapshot; `ExistingElementMatcher` (tested) finds the
  element a request would duplicate: a wall of the same thickness on the same level covering the
  centreline, or a column, door, window or opening of the same kind at the same place (10 mm).
- Doors and windows whose wall is not created now are hosted by the matching existing wall
  (`MapHostWallIds` merges created and existing walls), so they can be imported alone.
- The summary lists the elements that were already in the model (`SkippedCounts`).
- Not done on purpose: elements deleted from the drawing are not deleted from the model, and a wall
  changed in the drawing is created again (Revit reports the overlap).

## Stage 17 - Import modules

**Requirement.** Next come floors, rooms, ceilings and roofs. Walls, columns and openings were
wired into the import command, the settings dialog and the summary one by one, so every new kind
of element would have touched all of them. The structure should be flexible and easy to extend.

**Decision.** Every kind of element is an import module; the flow works with modules only. No
behaviour changes: the existing tests pass unchanged, and new tests run the whole flow with the
in-memory creators.

- `IImportModule` (Core): categories (check boxes), `Order`, `RegenerateAfter`, `CountInDrawing`,
  `Plan` (requests, elements already in the model) and `Create`. `WallImportModule`,
  `ColumnImportModule` and `OpeningImportModule` hold what the command did before.
- `ImportCoordinator` orders the modules, plans, creates and regenerates; `ImportBag` carries the
  module options (`ColumnImportOptions`, `OpeningImportOptions`) and the data modules share
  (`HostWallMap`: walls created now or already in the model, for the doors and windows).
- `ImportModuleResult` is the same for every module: entries, notes, extra summary sections (the
  opening marker issues) and `WithCommitOutcome` for elements Revit removed at commit.
- Add-in: `ImportModuleCatalog` registers the modules; the settings dialog builds its check boxes
  from the module categories; `ImportSelectionPreferences` keeps the choices by category key, so a
  new module is imported by default; the summary is written from the module results.
- How to add a module (for example floors) is described in `docs/import_modules.md`. A drawing of
  another kind (a section for extrusion roofs) would be a separate ribbon command reusing the same
  pattern.

## Stage 18 - Folders by feature, one type per file

**Requirement.** The structure should be modular, easy to extend and easy to read. Walls and
columns were spread over technical folders (`Dxf`, `Models`, `Rules`, `Services`, `Geometry`,
`Building`) while openings had their own folder; 30 files held several types; some names no longer
matched what the classes do.

**Decision.** Organise the core by feature, as the import modules are. No behaviour changes: the
same tests pass (309 core, 88 Revit adapter tests), the build has no warnings.

- Core folders and namespaces: `Walls`, `Columns`, `Openings` (each with its rule, reading,
  interpretation, requests, validation, creator interface and import module), `Import` (the
  modular import, session options, placement, elements already in the model,
  `BuildingModelService`), `Dxf` (loading, line extraction, the analysis pipeline, the simulation
  output), `Geometry` (shared 2D algorithms), `InMemory`, `Composition`. The old `Building`,
  `Models`, `Rules`, `Services` and `IO` folders are gone. Files were moved with `git mv`, so their
  history is kept.
- One type per file: 30 files were split with a small Roslyn tool (doc comments travel with their
  types); `RevitImportBatch.cs` was split by hand because of its `#if` block.
- Test folders mirror the core folders; `LengthUnitConverterTests` moved to the Revit adapter
  tests, next to the class it tests.
- Unused `using` directives were removed (IDE0005) and every using block is sorted. Revit
  sources are compiled twice (without and with `REVIT_API_AVAILABLE`), so usings needed only by
  the Revit API code were kept.
- Renamed: `ColumnImportSettingsForm` → `ImportSettingsForm`, `ColumnSettingsCommand` →
  `SettingsCommand` (the ribbon button keeps its internal name).

## Stage 19 - One Revit writer per kind of element

**Requirement.** `RevitApiDocumentContext` (about 730 lines) created walls, columns in three ways,
doors, windows and openings, flipped doors and windows, and ran the batch; `RevitElementResolver`
(about 650 lines) resolved levels, wall types, column types and door/window types. Floors would
have made both larger again.

**Decision.** Split by kind of element, keep the public surface. No behaviour changes: the code was
moved, not rewritten, and the add-in and the tests use the same `IRevitDocumentContext`.

- `RevitApiDocumentContext` is a **facade**: it builds one writer per kind of element and
  delegates (`RevitWallWriter`, `RevitColumnWriter` with `RevitColumnSolidWriter` for columns
  without a family, `RevitOpeningWriter`).
- The resolver is split into `RevitLevelResolver` (shared; it also checks that the top level is
  above the base level, which three writers did by hand), `RevitWallTypeResolver`,
  `RevitColumnTypeResolver` and `RevitOpeningTypeResolver`; `RevitParameters` holds the parameter
  helpers they share.
- The batch no longer knows about doors: writers that defer work implement
  `IRevitBatchParticipant` (started, before commit, ended). The opening writer collects the door and
  window flips and applies them before the commit; a floor writer could take part the same way.
- The Revit project is organised by feature like the core: `Walls`, `Columns`, `Openings`,
  `Import` (batch, failure handler, warnings, existing elements) and `Common`.
- The unused `GetOpeningTypeKeys` of the context was removed (the settings dialog reads the types
  itself).

## Stage 20 - Drawing input for modules, layer rules as data

**Requirement.** A new module (floors, rooms) had to add its elements to
`CenterLinePipeline.Result`, so every new kind of element changed the analysis class. Wall and
column layer names were fixed in code (`WALL-*`, `COLUMN*`), while doors and windows were already
defined by data (`OpeningDefinitionRegistry`).

**Decision.** Keep the analysis for what belongs together, give modules the document for the rest,
and make the layer rules data. No behaviour changes with the defaults.

- `AnalyzedDrawing` (the loaded `DxfDocument` with its analysis) is the input of the modules
  (`ImportPlanContext.Drawing`, `IImportModule.CountInDrawing`); `CenterLinePipeline.AnalyzeDrawing`
  returns it. Walls, columns and openings stay in one analysis because they depend on each other
  (openings bridge wall gaps and are attached to footprints; columns close gaps); a floor module
  reads its outlines from `AnalyzedDrawing.Document` with its own reader, without touching the analysis.
- `WallLayerRule` takes its base names and `ColumnLayerRule` its names and prefixes as data;
  `LayerRules` groups them (`LayerRules.Default` is the standard naming). The pipeline passes them to
  the line classifier, the wall models and the column reader. A layer mapping file for other office
  standards can now be added without changing the analysis.

## Stage 21 - Settings by module, no global preferences

**Requirement.** The settings dialog (about 840 lines) drew the options of every module itself,
so a new module meant editing it. Choices were kept in three static classes
(`ImportSelectionPreferences`, `ColumnImportPreferences`, `OpeningImportPreferences`) read and
written from anywhere, and the rules that turn them into module options (for example "round solids
→ the DirectShape key") lived in the import command, untested.

**Decision.** Each module brings its own section; choices live in one settings object that is
passed around; the choice → option rules move to the core and are tested. The dialog looks and
behaves as before.

- Core: `ImportSelectionSettings`, `ColumnImportSettings` (with `CircularColumnMode`) and
  `OpeningImportSettings`, each with `ToOptions()` (and `CreateRegistry()` for the opening heights);
  covered by `ImportSettingsTests`.
- Add-in: `ImportSettings` groups them; `ImportSettings.Session` is the one instance kept for the
  Revit session and is passed to the dialogs and commands (no other global state).
- `IImportSettingsSection` (Composite): `CreateControls`, `Refresh` (the chosen categories changed),
  `Confirm` (checks, may ask the user), `Save`. `LevelSettingsSection`, `ColumnSettingsSection` and
  `OpeningSettingsSection` hold what the dialog did before; `ImportSettingsForm` only shows the
  Import group, arranges the sections and runs their checks.
- `ImportModuleCatalog` now registers, for each module, its settings section
  (`CreateSettingsSections`) and its options (`CreateModuleOptions`), next to the module itself.
- On *Continue* the column checks now run before the door and window check (the sections are
  checked in display order); otherwise the dialog behaves as before.

## Stage 22 - Floors: reading slabs and finishes

**Requirement.** Import floors. A storey has a structural slab and, per room, screed and a finish
(carpet, ceramic, parquet); in Revit they are all Floor elements laid one above the other, and the
screed thickness depends on the finish.

**Decision.** Slabs and finishes are drawn on their own layers, `FLOOR-STRUCTURAL-<cm>` and
`FLOOR-FINISH-<code>-<cm>`; the storey level is the top of the finished floor and one build-up
depth per storey links the rest: slab top = level − build-up, screed = build-up − finish. Screed
and finish become one Revit floor (see [Floors](floors.md)). This stage adds the host-independent part:

- `FloorLayerRule` reads kind, code and thickness from the layer name (names and keywords as data).
- `FloorLoop` keeps polyline arcs (bulges) and a tessellated outline for checks; `FloorBoundary`
  adds holes. `FloorReader` nests the outlines of each layer: inside → hole, inside a hole →
  floor again.
- `FloorBuildUpCalculator` works out the screed; `FloorInterpreter` reports overlaps, finishes that
  do not fit the build-up, thin screeds and finishes off the slabs.
- `DxfPlanCoordinates` reads polyline vertices in world coordinates. A polyline with a −Z normal
  stores mirrored vertices; the column reader read them raw, so such a column landed on the other
  side of the plan. The floor and column readers now use it; wall lines (`LINE`) and circle
  centres are already world coordinates (checked by round-trip tests in `DxfPlanCoordinatesTests`).
- Outlines Revit cannot use are caught early: `FloorLoop.IsSelfIntersecting` rejects crossing or
  pinched outlines (also a symmetric figure eight, whose net area is zero), holes touching their
  floor or each other are reported (`FloorLoop.DistanceTo`), and a closed polyline without area
  gets its own message instead of "not closed".

## Stage 23 - Floors in Revit

**Requirement.** Create the slabs and finishes of Stage 22 in Revit, with types that match the
drawing, and let the user choose the build-up and the types.

**Decision.** A floor module like the others ([Import modules](import_modules.md)), so the dialog, the batch and
the summary needed no change:

- `FloorImportModule` (order 150) with the categories *Slabs* and *Floor finishes*; it reads the
  floor layers from the drawing itself and reports the checks as summary sections.
- `FloorCreationRequest` carries the outline with holes, the height offset (slab −build-up,
  finish 0) and a `FloorTypeProperties`: the layers from top to bottom and the template type.
- `FloorFinishTypeMap` maps finish codes to the Revit floor type a finish type is made from; the
  settings dialog lists the codes of the DXF (`FloorSettingsSection`).
- In Revit, `RevitFloorTypeResolver` duplicates the template and replaces its layers (named by
  `FloorTypeNaming`, reused when the name exists); `RevitFloorWriter` turns bulges into arcs and
  sets the height offset. Floors already in the model are matched by kind, level, centroid and
  area (`ExistingFloor`, `ExistingElementMatcher.FindFloor`).

## Stage 24 - Settings dialog with pages

**Requirement.** With the floor settings the dialog stacked every group in one column and grew
taller than the screen, so the buttons could not be reached.

**Decision.** One page per kind of element, in a landscape dialog:

- `PagedSettingsForm` (no Revit dependency) is the frame: a sidebar with the title and the page
  navigation (`SettingsNavigationButton`), the page on the right, a button bar; `SettingsTheme`
  holds the colours, fonts and button styles. The dialog takes 80 % of the screen working area,
  so it has the aspect ratio of the screen, and is resizable; a page scrolls (in both directions)
  instead of cutting off a group.
- `ImportSettingsPage` defines the pages (*General*, *Walls and columns*, *Doors, windows and
  openings*, *Floors*) and which categories each shows; `IImportSettingsSection.Page` puts a
  section on its page. A page shows its category check boxes on the left and the groups of its
  sections on the right, flowing from left to right.
- The navigation shows under every page what it will import (*Walls 42 · Columns 18*, or *Not
  imported*). A section that refuses the choices on *Import* brings its page to the front.
- The floor section was split into *Heights and slab type* and *Finish types*.

## Stage 25 - Compact pages, opening types on the page

**Requirement.** The landscape dialog was wider than its content; the column family buttons sat
far from their lists; the door and window types were still edited in a separate dialog, and the
page showed a red line counting the codes without a type.

**Decision.**

- The category check boxes form a row at the top of every page (`SetPageTop`), the groups stand
  below it. Every group is as wide as the widest group of all pages, so their right edges line
  up; the dialog opens just wide enough for them and as high as its highest page
  (`PagedSettingsForm.FitToPages`), within the screen.
- *Load circular Family* and *Load square Family* sit right after their type lists.
- `OpeningTypeMapForm` became `OpeningTypeMapEditor`, which builds two groups of the *Doors,
  windows and openings* page: *Default heights* and *Door and window types* (the table and the
  file buttons). Like the floor page, the choices are checked and stored with the dialog
  (`OpeningSettingsSection.Confirm`, `Save`); when the chosen categories change the table lists
  the codes of the new choice and keeps the types already given. The red count line was removed:
  the table itself shows the codes without a type.

## Stage 26 - Heights in the order of the site

**Requirement.** The first try in Revit failed: floor types were refused with a wrong end cap.
Then the heights were reconsidered: with the level at the finished floor the walls started 7 cm
above the slab, and setting out, quantities and the +1 m line follow the order of the site:
slab, walls on the slab, screed and finish between the walls.

**Decision.**

- Floor types get no end wrapping (`EndCapCondition.NoEndCap`, `OpeningWrappingCondition.None`),
  which Revit requires for floors; `CreateSimpleCompoundStructure` makes wall-like structures.
- The storey level is the **slab top**: the slab has no offset, screed and finish have their top
  at level + build-up, the finished floor (`FloorBuildUpCalculator`). The old convention (level =
  finished floor) was removed, not kept as an option.
- Doors stand on the finished floor and sills are measured from it: `OpeningCreationRequestFactory`
  raises them by the build-up (passed in `OpeningImportOptions.FinishedFloorMm`); an empty opening
  without a sill starts at the slab, its top at the finished floor + height.
- Finishes are drawn between the walls: `FloorInterpreter` warns about a finish reaching more than
  5 mm into a wall footprint (`FinishUnderWall`).
- Walls bound to a top level end under the slab above: Top Offset = − the thickest slab of the
  drawing (`WallImportModule.SlabAboveMm`, `ElementPlacement.TopOffsetMm`), so wall quantities run
  from slab to slab.

After the second try in Revit (doors and wall tops right, but a 7 cm strip of wall under every
door, and the slab thickness of a level known nowhere):

- Under every door a rectangular wall opening runs from the level up to the door
  (`OpeningCreationRequest.OpenBelowMm`, `RevitOpeningWriter.CutBelow`): a door family only cuts
  the wall from its own bottom, on site the doorway is open down to the slab.
- The slab of a level is not stored on the level (Revit has no such property, and a stored copy
  could disagree with the model); it is read from the model. *Slab above* on the *General* page
  (`LevelSettingsSection`, passed as `WallImportOptions`) takes the deepest floor of the top
  level (`RevitFloorDepth`), else the thickest slab of the drawing. When the top level has a slab
  over the wall, the wall is attached to it (`Wall.AddAttachment`, Attach Top), so it follows a
  later change of that slab.

## Stage 27 - Room finishes and thresholds

**Requirement.** Drawing every room's finish outline is slow and must follow the wall faces
exactly; the finish of a room should come from the room itself.

**Decision.** Both ways stay, in the same drawing: a text on a finish layer standing in a room
gives the whole room that finish and its name; a drawn outline wins in its room (for complex rooms
and rooms with a special part). The room outlines come from Revit rooms, which close at doorways
and follow wall faces and columns, rather than being worked out from the drawing: Revit already
solves this, and the rooms are useful themselves (names, areas, finish schedules). Lines on
`ROOM-SEPARATION` close open plans. Thresholds will be separate floors, so their type can be
changed in Revit (marble) later.

**Host-independent part.** `FloorReader` reads the labels (`RoomFinishLabel`) and separation
lines (`RoomSeparationLine`); `FloorInterpreter` checks a label's finish like a drawn one and drops
labels inside drawn outlines; `RoomFinishMatcher` gives rooms (`RoomOutline`) their labels and
reports labels outside rooms, rooms with conflicting labels and rooms without a finish.

**Revit part.** `IRoomHost` (Core) lets `FloorImportModule` place the rooms of the level and
describe them; `RevitRoomHost` draws the separation lines in a floor plan view, places rooms with
`NewRooms2` and reads their outlines at the wall faces, `InMemoryRoomHost` stands in for tests.
The room finishes are worked out in `Create`, not `Plan`, as the rooms only exist once the walls
do; to see the columns too, the floor module now runs after them (order 250). Each room gets a
finish floor (`RF-<room id>`), its name and its *Floor Finish*. The first try in Revit set the
room base at the finished floor too; the rooms had no area, as the template level computes rooms at
height 0 ("Room's lower offset is above the Computation Height"), so the room base stays at the level.

**Thresholds.** `ThresholdPlanner` finds the doorways of doors and passages (width × wall
thickness) and takes the finish of the room the leaf opens into, else the other side, or one fixed
finish (`FloorImportOptions.ThresholdCode`). Each is a floor of its own with a threshold type
(`FloorTypeProperties.Threshold`, named `Threshold ...`), so all thresholds can be turned into
marble in Revit at once, as decided.

**Settings.** The *Floors* page got a *Rooms and thresholds* group (`FloorImportSettings.UseRoomLabels`,
`CreateThresholds`, `ThresholdCode`, `ThresholdThicknessCm`). The room option is locked, with a
note, while there are no walls in the model and none chosen for the import, as the rooms are
bounded by them.

**Level marks.** Deliberate level changes (steps, a lower bath) come from level mark blocks
on `FLOOR-LEVEL` with the level in metres (`±0.00`, `+0.30`), as architects draw them; a layer of
its own keeps the drawing standard and avoids reading other blocks' attributes by mistake. The
storey datum is the level written most often, so the same rule works on every storey
(`+3.50` / `+3.80`) without tying the marks to the Revit level elevation. The slab stays at the
level and the screed takes up the offset (`FloorBuildUp.LevelOffsetMm`); a sunken slab, where a
lowered finish no longer fits above it, is reported and left for a later stage, as are ramps.

**Openings below doors hidden.** The wall opening cut under each door for the threshold showed
its outline across the doorway in plan and had to be hidden by hand. The opening writer now hides
these openings in every view of the project at the end of the batch (`RevitOpeningWriter.HideInViews`);
the walls stay open. A view made after the import still shows them, so the summary lists the doors
and tells how to hide them there (*Openings below doors*).

Also in this stage:

- Layers switched off or frozen are not read (`DxfHiddenLayers`, applied by `DxfReader`): users
  hide what should not reach Revit, or everything but the building elements to keep a large
  drawing fast.
- Default door and window types: two lists under the type table set the `*` rows of the map
  (`OpeningTypeMap.DefaultOf`, `WithDefault`), kept in step with the *(no TYPE)* rows.

## Stage 28 - Floor zones, slab steps, raised and sloped floors, ramps

**Requirement.** The physical tests showed floors that one finish per room cannot describe:
nested finishes, slabs dropped under wet areas, raised bases, sloped showers and ramps.

**Decision.** One drawing rule for everything built up from the floor: every line is the
finished face of a material, and the drawing, not a setting, decides the body, so that the
takeoffs follow the drawing. Each case gets a layer of its own where its geometry differs.

**Floor zones.** A dark marble floor with a light marble border around a parquet middle was drawn
as nested outlines on finish layers; these were overlaps and nothing was made. Zones are closed
outlines on one layer, `FLOOR-ZONE`, each taking the finish of the label standing in it, like the
rooms; the room keeps its main label and its finish is cut around the zones (`FloorZonePlanner`,
`FloorImportModule.CutZones`). The room is not divided. So that takeoffs can be grouped by room,
every room finish and zone gets the room's number and name in *Comments*, and the room's *Floor
Finish* lists all its finishes. A level mark written `±0.02` was read as +2 cm while meant as
-2 cm: `±` is now only accepted before zero. The Doxygen warnings that had crept in since the
openings were added are gone: records are declared `record class`, which Doxygen reads as
classes, and lists stand in `<remarks>` (see [Generating the documentation](documentation.md)).

**Slab steps.** An area lowered further than its screed allows was only reported. As agreed, the
user draws the outline of the lowered part on the slab layer; the program does not guess where
the slab changes level, as that is usually under a wall axis or a door, not at the room's edge.
Plans give finished floor levels while the slab of a wet area or a terrace usually drops further
than its finished floor (25 cm for the pipes against 2 cm), so both are read: a slab level written
in the outline on the slab layer gives the drop and the screed fills up to the finished floor;
without one the slab follows the lowest level mark in it. A hole with neither stays a hole
(`SlabStepPlanner`, `FloorBuildUp.SlabOffsetMm`). A screed thicker than 15 cm is now a warning
(`ScreedTooThick`).

**Raised floors.** A sculpture base clad in marble, with a 3 cm top reaching 2 cm beyond 2 cm
sides, led to the drawing rule above. Nested finish outlines around a body are a raised floor
(`RaisedFloorPlanner`): the outermost (or the one on the label's layer when they coincide) is the
top, the next the side cladding, the innermost the body: concrete (a slab step; slabs of another
slab layer inside a slab are now steps too), a drawn fill (`FLOOR-FILL-<material>`) or a fill
worked out from the cladding. Rooms are cut around steps and raised floors inside them; the room's
finish runs under a side cladding up to the body, so that the cladding stands on the finished
floor (first the cladding stood on the finish but the finish stopped at its face, leaving nothing
under it). The side cladding is a slab edge with a generated profile (`RevitSlabEdgeCladding`);
its side and offsets are still to be checked in Revit.

**Sloped floors.** The bathroom's shower was drawn with loose lines on `FLOOR-ZONE`. A slope is
geometry, not a material, so it got its own layer, `FLOOR-SLOPE`: the area's outline, the drain's
outline (or a circle) inside it and optional creases; the level marks give the drain's and the
edges' levels as everywhere else. The shower is a floor of its own with a variable screed whose
top is shaped in Revit (`FloorSlopePlanner`, `FloorShape`, `RevitFloorWriter`), the same
machinery the ramps use.

**Ramps.** Drawn like the other floors, by their outline on `FLOOR-RAMP`, one running line and a
level mark at each end of it; the drawing decides the body, as for raised floors: a slab around it
slopes with it, a fill outline is a fill, and without either the screed takes up a small rise.
Revit floors take a slope arrow, so a ramp and its slab are planes along the same arrow
(`FloorRampPlanner`, `FloorSlopeArrow`); a ramp in its screed reuses the shape editing of the
showers. The template got an entrance ramp from -0.45 up to ±0.00 on a slab of its own, and the
landing outside the entrance, where no room is, a drawn finish: a closed outline on a finish
layer, named by the label in it (its comment, after the room around it when there is one).

## Stage 29 - Curved walls

**Requirement.** The wall reader took only `LINE` entities, so arcs, circles and polylines on
wall layers were silently left out.

**Decision.** Curved walls follow the rule of the straight ones, two faces on the wall layer the
thickness apart: `CurvedWallFinder` pairs concentric arcs and circles, the footprint is the ring
sector between them and Revit gets the wall on its centre line arc. Polylines' straight segments
are wall lines now too. Curved walls stay in the wall module rather than a module of their own:
the same category, types and existing-element matching, and their joins with straight walls and
later their doors need both kinds together. Doors and windows in curved walls are left for a
later stage.

## Stage 30 - DWG input next to DXF

**Requirement.** Users save their plans as DWG, and converting every plan to DXF by hand before
the import is an extra step that loses time and invites mistakes.

**Decision.** Rewriting every reader for another library would have touched all of them, so DWG
gets an intermediate layer instead: ACadSharp reads the DWG and `DwgDocumentConverter` turns it
into the netDxf document the readers already use; only the entry point (`DxfReader`) chooses by
the file's extension. The shorter way, writing a DXF with ACadSharp and loading it with netDxf,
failed: netDxf rejects the objects section ACadSharp writes. A dynamic block's anonymous block
keeps its link to its source block, and `DwgReadingTests` checks that the template saved as DWG in
AutoCAD reads exactly like the DXF. The same pattern lets a DWG linked into Revit feed the
readers. This layer was a first step: the readers still depended on netDxf, which Stage 34
removes.

## Stage 31 - Rename to Plan2BIM

**Requirement.** With DWG input, floors and a future IFC output the name DxfToRevit no longer
described the product, and "Revit" in a product name is Autodesk's trademark.

**Decision.** The product is now "Plan2BIM for Revit". The rename is complete rather than
cosmetic: projects, namespaces, the solution, the add-in ids, the vendor id, the install folder,
the installer AppId, the generated family names and the DirectShape application id all say
Plan2BIM. Plan2BIM is therefore a new product beside DxfToRevit, which is deprecated and keeps its
last release; installing one never upgrades or removes the other. The project history before this
stage uses the old names.

## Stage 32 - Linked DWG

**Requirement.** Architects link the plan into Revit rather than keeping it as a file on the side;
the import should read the linked drawing where it stands in the model.

**Decision.** A drawing linked into Revit is a source of the import, not a kind of element, so it
is a module of its own beside the element modules, which do not change. Revit's geometry of the
link has lost the block attributes and texts, so the linked file is read as before and the link
only gives its place: `RevitLinkedDrawingReader` finds the CAD links with their file, level and
transform, `LinkedDrawingPlacement` turns the transform into a turn and a move (refusing mirrored,
tilted and scaled links), `LinkedDrawingUnits` refuses links whose import units are not
millimetres or whose scale factors are not 1 (the first Revit trial showed the values Revit gives:
"millimeter", 1, 1), and `DxfDocumentPlacement` moves the loaded drawing there before the readers
see it. The modules, the existing-element matching and the writers then work in model coordinates
as they always did. `DrawingPlacementTests` checks that the template, read turned and moved, gives
the walls, columns, openings with their handing, floors, labels and level marks of the unmoved
drawing, moved the same way.

## Stage 33 - Layer mapping

**Requirement.** Drawings on an office layer standard should be read without renaming their
layers in AutoCAD.

**Decision.** Like the linked DWG, the map works on the loaded drawing before the readers see it,
so no element module changes: `LayerMapRule` turns a pattern (`{n}` a number, `*` any text) and a
Plan2BIM layer into a whole-name, case-insensitive match; `LayerMap` uses the first matching rule;
`DrawingLayerMapping` moves the model-space entities of mapped layers onto the Plan2BIM layers,
leaving layers `LayerRules.IsRead` already reads alone. The pipeline records each entity's layer
before the map, so `LayerReport` can tell which layers carry drawing that nothing reads, and the
summary and the Layers page (`LayerSettingsSection`) show it. Rules are kept for the session and
in a `Layer;ReadAs` text file (`LayerMapFile`). `LayerMapTests` reads the template saved on other
layer names and checks that, with the map, it gives the walls, columns, openings and floors of
the template.

The first Revit trial showed that an empty grid of patterns was not understood, and that the map
must stay an extra for drawings not prepared for Plan2BIM. The page therefore lists only the
layers of the drawing without Plan2BIM names, each with a **Read as** list (`LayerTargets`: the
usual layers, and whether a typed one is read); `LayerMap.WithChoices` turns the choices into
exact-name rules. Patterns stay in the core and in map files. Wall layers also take decimal
thicknesses (`WALL-12.5`), for plasterboard walls.

The second trial asked for a way back to the drawing without leaving the dialog: **Reload
link** closes the settings with `DialogResult.Retry`, which stores the choices like Import;
`ImportDxfCommand` then reloads the CAD link (`RevitLinkedDrawingReloader`, `CADLinkType.Reload`),
reads the file again and opens the settings again on the Layers page. Opening the dialog again,
rather than updating it in place, keeps every page built from one analysis of the drawing.

## Stage 34 - Drawing sources: a layered core with inverted dependencies

**Requirement.** The readers depended on netDxf, and DWG reached them only through a netDxf
document (Stage 30), so every new format and every library change touched the core. The core,
which holds the rules of the product, should not depend on how a drawing is stored.

**Decision.** The dependency is inverted: the core defines what it needs, a drawing model and a
source interface, and the format libraries are moved to the outer layer, into sources that
implement that interface. Before, the core referenced netDxf and DWG was converted into it; now
the sources reference the core, and the host joins them at start-up.

```mermaid
flowchart BT
    subgraph before["Before (Stage 30)"]
        b_core["Plan2BIM.Core<br/>readers on netDxf documents"]
        b_netdxf["netDxf"]:::lib
        b_acad["ACadSharp"]:::lib
        b_core --> b_netdxf
        b_core -- DwgDocumentConverter --> b_acad
    end
    subgraph after["After (Stage 34)"]
        a_core["Plan2BIM.Core<br/>PlanDrawing, IDrawingSource, DrawingReader"]:::core
        a_dxf["Plan2BIM.Sources.Dxf<br/>DxfDrawingSource"]
        a_dwg["Plan2BIM.Sources.Dwg<br/>DwgDrawingSource"]
        a_netdxf["netDxf"]:::lib
        a_acad["ACadSharp"]:::lib
        a_host["Hosts<br/>add-in, console, desktop app, tests"]:::host
        a_dxf --> a_core
        a_dwg --> a_core
        a_dxf --> a_netdxf
        a_dwg --> a_acad
        a_host -. registers .-> a_dxf
        a_host -.-> a_dwg
        a_host --> a_core
    end
    classDef lib fill:#f6e7e7,stroke:#a54a4a
    classDef core fill:#e6f2e6,stroke:#4a8a4a
    classDef host fill:#fff6e0,stroke:#a5844a
```

An arrow points from a project to the project it references. In the new structure the core
references no CAD library, and nothing in the core knows which formats exist.

- **Drawing model.** The core has a drawing model of its own (`Plan2BIM.Core.Drawings`):
  `PlanDrawing` with its layers and entities (`DrawingLine`, `DrawingArc`, `DrawingCircle`,
  `DrawingPolyline`, `DrawingText`, `DrawingBlockReference` with its `DrawingBlock`), in world
  millimetres seen from above.
- **Sources.** A source (`IDrawingSource`) turns a file into the model: `DxfDrawingSource` in
  `Plan2BIM.Sources.Dxf` with netDxf, `DwgDrawingSource` in `Plan2BIM.Sources.Dwg` with
  ACadSharp, directly and without netDxf. The host gives the sources to `DrawingReader` (the
  add-in at start-up, the console through DI, the tests in a module initializer), which chooses
  one by the file's extension. A new format is a new source; a library change stays in its source.
- **Work on the model.** The readers, the placement of a linked drawing (`PlanDrawing.Place`),
  hidden layers (`PlanDrawing.WithoutHiddenLayers`) and the layer map (`DrawingLayerMapping`) work
  on the model. The sources resolve what is format-specific: a stretched dynamic block's name,
  plain multiline text, and coordinates stored in an entity's own system (`ObjectCoordinates` for
  DWG). That also fixed an inconsistency: an arc or circle drawn from below was mirrored by the
  reader, which was right for the DWG converter's raw centres but wrong for netDxf's world
  centres. The DWG keeps AutoCAD's handles now.
- **Simulation output.** The simulation output is written from the model (`DxfDrawingWriter`,
  `DxfSimulationWriter`), so `Run` left the pipeline: the console and the desktop app call the
  writer after `AnalyzeDrawing`.
- **Tests.** Every test passed unchanged in substance; `DwgReadingTests` still checks the
  template saved as DWG against the DXF.
- **Names.** With the core free of netDxf, its types dropped the `Dxf` prefix: the `Dxf` folder
  became `Pipeline` (`CenterLinePipeline`, `AnalyzedDrawing`, `PlanGeometryReader`,
  `PlanLineModel`, `PlanArcModel`), and the readers and services became `ColumnReader`,
  `FloorReader`, `OpeningReader`, `LineClassifier`, `LineClassificationService`,
  `LineImportService`, `ClassifiedLine`, `BuildingExportFromDrawing` and `DrawingLayerMapping`.
  The earlier stages keep the names of their time. The add-in followed: `ImportDxfCommand` became
  `ImportDrawingCommand` (with its manifest entry and the `ImportDrawing_*` ribbon icons), and
  `ImportSettingsContext.DxfLoaded` became `DrawingLoaded`. Only the sources still carry the
  format in their names, where it belongs.

## Stage 35 - Drawing units

**Requirement.** Every drawing was taken to be in millimetres. A plan drawn in centimetres,
common in practice, gave walls ten times too small without a word, and a link of it was refused
unless its Import Units were millimetres, which made Revit show it ten times too small.

**Decision.** The unit a file declares (`INSUNITS`) cannot settle it: a metric template declares
millimetres and a drawing in centimetres keeps it. The wall layers can: `WALL-20` says the faces
are 20 cm apart, so `DrawingUnitResolver` measures the distance from each wall line to the nearest
parallel line beside it and lets it vote for the unit that makes it 200 mm. The unit used is the
user's choice, else the measured one, else the declared one, else millimetres
(`DrawingUnitResolution`, in the summary with a warning when they disagree). The sources keep the
file's own coordinates and give the declared unit (`PlanDrawing.Unit`); `CenterLinePipeline`
scales the drawing to millimetres (`PlanDrawing.InMillimetres`, `DrawingEntity.Scale`) before it
places it, so the core still works in millimetres only. The add-in shows the findings in a
*Drawing units* group on the General page (`UnitSettingsSection`) with a unit to choose, and
`LinkedDrawingUnits.Mismatch` now asks for the link's Import Units to be the drawing's unit rather
than millimetres. Attribute values stay in centimetres, whatever the drawing's unit. The remaining
"DXF" wording of the add-in's texts became "drawing" in passing.

## Stage 36 - Checks before the import, default settings

**Requirement.** Problems surfaced only in the summary, after the elements were in the model: a
layer nobody had mapped, a door code without a type, a unit taken for granted. The user asked for
a final check before the import and a way back after it. The Settings command and the import also
showed the same dialog, so a choice for one drawing (its levels, its layers) was mixed with the
choices that hold for every import.

**Decision.**

- The *General* page holds the levels, the drawing units and the existing elements; every length
  is shown and typed in the project units (`LengthBox`, metric or imperial). The summary has a
  copy menu.
- The import dialog checks the choices while they are made: every section reports a
  `ChecklistStatus` (`IChecklistItem`, and `ICategoryChecklist` per category), a page with a
  warning is amber in the navigation and one with an error is red, and the error list under the
  pages (`ProblemList`) names each item with a link to its page. An error disables *Import*. A bar
  at the top shows the drawing, with another link or file to choose and *Reload*.
- A layer of the drawing without a Plan2BIM name must be assigned or ignored on purpose:
  *Ignore* is stored as the target `-` (`LayerMapRule.NotReadTarget`), skipped by
  `DrawingLayerMapping` and kept in map files. The Read As cell behaves like the door and window
  type cells: a right-click menu, and the choice counts at once.
- A simulation of the import would have to repeat every Revit rule (joins, types, rooms) and
  could still differ from the result. The review therefore is the real import, inside a
  `TransactionGroup`: the summary offers **Keep** (assimilate) and **Back** (roll back and open the
  settings again on the last page). Rooms numbered by the import are rolled back with it.
- The tests in Revit showed two wall faults, fixed here: existing curved walls are matched by
  their ends and middle point (`ExistingElementMatcher`, `RevitExistingElementReader` reads arcs),
  and a wall running into the join of a straight and a curved wall is pulled back to the face of
  the wall it meets (`CurvedJoinBranchTrimmer`), with joins disallowed at that end
  (`WallSolid2D.UnjoinedStart`/`UnjoinedEnd`, `WallUtils.DisallowWallJoinAtEnd`), so Revit no
  longer reports the walls as overlapping.
- The default settings are stored on the computer (`UserDefaults`, JSON in
  `%APPDATA%\Plan2BIM\UserDefaults.json`): units, unconnected height, the categories checked by
  default, skip existing, the user layer map file, the column options and types, the opening
  heights, the standard door and window type file with the default door and window types, and
  the slab and floor options. The Settings command edits only these
  (`ImportSettings.LoadDefaults`, *Default Settings*); the parts that belong to a drawing or a
  project (levels, the layers of a drawing, TYPE codes, finish codes) are left out. The session
  settings start from the defaults (`ImportSettings.Session`, `Apply`), and *Save as defaults* in
  the import writes the current choices back (`ToDefaults`). A missing or damaged file falls
  back to the built-in values; `UserDefaultsTests` checks the round trip.
- The texts of the dialogs were reviewed for one professional style: Revit's own terms (*Base
  Constraint*, *Top Constraint*, *Unconnected Height*), title case for groups, buttons and column
  headers, and messages that state the problem and then the action.

## Stage 37 - Documentation review and diagrams

**Requirement.** Before the next round of fixes, every file and member description and every
guide should match the code, in professional English, and the diagrams should be real diagrams.

**Decision.**

- The XML comments were checked for informal wording, outdated names and missing summaries
  (none were found) and brought up to date where Stage 36 had changed the meaning: the settings
  now start from the default settings rather than being kept for the session, and the import
  command's flow names floors, Keep and Back. Comments and guides use British spelling
  throughout (*centre line*, *millimetre*, *colour*); identifiers keep their names.
- The guides follow Stage 36: the user guide describes the error list, *Save as defaults*,
  Keep and Back, the *Default Settings* and the Layers page with *Ignore*; [Revit add-in](revit_addin.md)
  describes the checks and the default settings. The user guide and Stage 35 said that block
  attributes are millimetres; `OpeningAttributeParser` reads them in centimetres, and both texts
  now say so. The table of stages above was completed from Stage 22 on.
- Graphviz is enabled (`HAVE_DOT = YES`): the reference has inheritance, collaboration, call and
  caller graphs as interactive SVG. The text diagrams of [Architecture](architecture.md) and [Import modules](import_modules.md)
  became Graphviz graphs, and [Revit add-in](revit_addin.md) (the import flow with the default settings, the
  checks, Keep and Back) and [Centerline pipeline](pipeline.md) (the stages) gained one. A graph is written in the
  page itself, so it changes with the text.
- This history had grown one long stage after Stage 26, with DWG, the rename, the linked
  drawing, the layer map and the drawing sources as numbered steps inside it. Each is now a stage
  of its own (27 to 35) with its requirement and decision, and Stage 34 shows the inverted
  dependencies of the drawing sources as a before-and-after graph.
- The build and Doxygen run without warnings.

## Stage 38 - Floor import split into creators

**Requirement.** `FloorImportModule` had grown, stage by stage, to about a thousand lines: the
plan, and the creation of room finishes, zones, raised floors, sloped areas, ramps, thresholds and
the level report in one class. It should be easier to read and to change one kind of floor
without touching the others, with no change in what the import does.

**Decision.**

- `FloorImportModule` keeps its public members and does what a module does: counts, plans the
  drawn floors and runs the steps of `Create` in order.
- Each kind of floor worked out while creating has an internal creator of its own:
  `RoomFinishCreator` (room labels, the slab steps in rooms and their levels), `FloorZoneCreator`,
  `RaisedFloorCreator`, `FloorSlopeCreator`, `FloorRampCreator` and `ThresholdCreator`. Their
  base, `FloorPartCreator`, leaves out the floors already in the model and finds the room around
  an outline, which every creator had repeated.
- What `Plan` prepares for them is `RoomFinishWork`, now a type of its own with the room level
  marks and the level format. The outline cuts (`FloorOutlineCuts`) and the summary sections
  (`FloorReportSections`, with the level report) are static helpers.
- The code was moved, not rewritten: all tests pass unchanged, and the build and Doxygen run
  without warnings.

## Stage 39 - Floor type templates no longer stack

**Requirement.** A test project gathered floor types such as
`CARPET 20 mm + screed 50 mm (LAMINATE 10 mm + screed 60 mm (Generic 150mm))`. When the finish
type map names no template, the import copies the default floor type, and Revit makes the type
used last the default: each import copied a type of the one before and put its name in brackets.
Different finishes and build-ups should still give different types, but the same finish should
keep one name from import to import.

**Decision.**

- `FloorTypeNaming.TemplateChain` reads the templates a type name says it was made from, nearest
  first, and only for names the import makes (a layer part, then the template in brackets).
- `RevitFloorTypeResolver` follows that chain from the template it found (the default floor type
  or the one in the type map) down to a type the import did not make, or the last one still in the
  project, and copies that one. The materials come from it too.
- The name is enough: no data is stored in the project, and the types left by earlier imports are
  recognised as well. Types no longer used can be removed with *Purge Unused*.

## Stage 40 - Unused class removed

**Requirement.** A check of every type of the program projects (the tests left out) for uses
outside its own file found one class that nothing in the program used.

**Decision.**

- `BuildingExportFromDrawing`, a facade from before the import modules that turned wall
  footprints and columns into host elements, was only registered in the dependency injection
  container and called by its own test. The import modules and `ImportCoordinator` do its work, so
  it was removed with its test and its registration.
- The in-memory host (`Plan2BIM.Core.InMemory`) is used only by the tests. It stays in the core,
  where the tests of the modules use it in place of Revit;  architecture no longer says the
  simulation tools use it.
- The other types that are not used outside their file are entry points (`Plan2BIMApplication`,
  loaded by Revit from its manifest, and the `Program` classes) and helper types nested in the
  class that uses them.

## Stage 41 - Unused methods removed

**Requirement.** After the unused class, the methods: the private members were checked with the
compiler's analysis of unused members, and every public and internal method was looked up in the
program code.

**Decision.**

- Removed, as nothing called them: `OpeningTypeMapEditor.DescribeUsages`,
  `RevitElementCreatePlanner.PlanWalls` and `PlanColumns` with the `MapMany` of the wall and
  column mappers, `DrawingReader.ReadAsync` and `OpeningDefinition.WithDefaults`.
- Removed, as only their own tests called them: `WallCreationRequestFactory.FromCenterLines` and
  `WallModelManager.CreateFromCenterLine`, from before walls were built from face pairs, and
  `LayerReport.ByRule`. The tests of the session options on walls now go through
  `FromWallSolids`, the path the import uses. `WallModelManager` no longer takes a layer rule,
  which only the centre-line path needed.
- Kept: shortcuts used by many tests (`CenterLinePipeline.Analyze`, `ImportSessionOptions.ForLevel`),
  `PlanTransform.Inverse`, the `AddPlan2BIMImportSession` hook for hosts that use the container,
  the column index constants of the settings tables, which name every column, and the methods
  Revit and Windows call.

## Stage 42 - Floor type lists without the types the import made

**Requirement.** The slab type and the *Based on Floor Type* lists of the floor settings offered
every floor type of the project, also the many the imports had made
(`CERAMIC-ANTISLIP 10 mm + screed 60 mm (Generic 150mm)`, ...). Since Stage 39 the import copies
the type such a type was made from, so choosing one only made the lists longer.

**Decision.**

- `FloorSettingsSection` leaves out a type whose name `FloorTypeNaming.TemplateChain` reads as made
  by the import and whose template is in the project; a type of the user's own that only looks
  alike, with no such template, stays in the lists.
- A saved choice of such a type (in the default settings) is shown as the type it was made from,
  which is the type the import uses, and is saved as that one.

## Stage 43 - Guide pages that read well on GitHub

**Requirement.** The guide pages in `docs` were written for Doxygen only. On GitHub, where most
readers open them, they showed Doxygen's ref and subpage commands, page labels after the titles,
and the Graphviz source of every diagram.

**Decision.**

- A link to another page is a Markdown link to its file, `[Floors](floors.md)`; Doxygen turns it
  into a link to the page, and GitHub opens the file. The page labels are gone; Doxygen takes the
  title from the first heading.
- The diagrams are Mermaid blocks. GitHub draws them, and Doxygen (1.18, the version used here)
  draws them in the browser with mermaid.js.
- The start page lists the pages with links instead of the subpage command, so in the generated
  site the guide pages stand side by side in the navigation tree rather than under the start
  page.
- The long pages begin with a contents list of links to their headings instead of Doxygen's TOC
  marker, which GitHub showed as text; Doxygen names the headings as GitHub does
  (`MARKDOWN_ID_STYLE = GITHUB`), so the same links work in both.
- [Generating the documentation](documentation.md) gives the rules for writing the pages.

---

# Part 3 - Class reference by need

Only the members that matter for understanding the flow are listed; every member is documented in
the generated API reference.

## Reading the drawing

| Class | Why it exists | Important members |
|-------|---------------|-------------------|
| `DrawingReader` | One place that reads a drawing file with path checks and consistent errors, with the source for its extension | `Read(path)`, `Default` (set by the host) |
| `PlanDrawing` | The drawing as the readers see it, independent of format and library | `Entities`, `Layers`, `Unit`, `InMillimetres(unit)`, `Place(placement)`, `WithoutHiddenLayers()` |
| `DrawingUnitResolver` | The real unit of a drawing, measured from the wall thicknesses, since the declared one is often wrong | `Resolve(drawing, chosen)`, `Measure(drawing)` |
| `DxfDrawingSource`, `DwgDrawingSource` | Turn a DXF (netDxf) or DWG (ACadSharp) into the model | `Read(path)`, `FromDocument(document)` |
| `PlanGeometryReader` | Plan-view lines with layer and handle | converts the drawing's lines to `PlanLineModel` |
| `ColumnReader` | Column sections from `COLUMN*` layers | `ReadColumns(drawing)`: closed polylines and circles, tiny sections skipped, ids `C001…` |
| `DynamicBlockNameResolver` (DXF source) | Stretched dynamic blocks have anonymous names | `Resolve(block)`: follows `AcDbBlockRepBTag` to the real name |
| `OpeningReader` | Opening markers from the model space | `ReadMarkers(drawing)`: kind lookup, +Z check, rectangle transform, hinge circle, attributes |

## Layer rules and classification

| Class | Why it exists | Important members |
|-------|---------------|-------------------|
| `WallLayerRule` | The single definition of a wall layer | `IsWallLayer(name)`, `TryGetThicknessMm(name, out t)`: `WALL-20` → 200 |
| `ColumnLayerRule` | The single definition of a column layer | `IsColumnLayer(name)`: `COLUMN`, `COLUMNS`, `COLUMN-*` |
| `LineClassifier`, `LineClassificationService` | Attach the rule result to each line | `Classify(line)`, `Classify(lines)` |
| `LineImportService` | Lines + classification in one call, reusing a loaded document | `Import(path)`, `Import(document)` |

## Wall geometry

| Class | Why it exists | Important members |
|-------|---------------|-------------------|
| `LineSegment2D` | Immutable segment in millimetres | `IsParallelTo`, `GetDistanceToParallelLine`, `OverlapsAlongLength` |
| `LocalCoordinateSystem2D` | Measure along and across a wall | `ToLocal`, `ToWorld` |
| `SegmentOverlapCalculator`, `SegmentOverlapGeometry` | The common stretch of two faces | `TryGetOverlapInterval`, `TryCreate` |
| `WallFacePairFinder` | Turn loose lines into wall face pairs safely | `FindPairs(lines)`: same layer, parallel, overlapping, one thickness apart; ambiguities rejected |
| `WallModelManager` | Wall models from face pairs | `CreateFromFacePair` |
| `OpenSideCenterLineBridger` | Keep a wall continuous across one-sided gaps and marked openings | `Bridge(walls, pairs)`, `Bridge(walls, pairs, openingOutlines, out openGaps)` |
| `LineIntersectionCalculator`, `LineSegmentEndpointAdjuster` | Corner geometry | `TryFindIntersection`, `TryJoinAtIntersection` (L), `TryExtendBranchToMainLine` (T) |
| `JunctionExtensionLimit` | Do not join unrelated walls | `ForPair`, `ForCrossingWall`: `(T_other / 2) / tan(α / 2) + 5 mm` |
| `WallCenterLineJunctionProcessor` | L and T junctions | `Process(...)`: extends ends to the intersections, within the limits |
| `CollinearCenterLineMerger` | One wall instead of fragments, but never across thicknesses or real gaps | `Merge(lines)`, `Merge(lines, thicknesses)` |
| `WallFootprintBuilder` | Closed wall rectangles for Revit and the simulation | `Build(centerLine, thickness)`, `BuildMany` |
| `PolygonMetrics2D` | Column and marker geometry | `TryGetAreaCentroid`, `TryGetOrientedRectangle`, `ContainsPoint`, `DistanceToSegment` |

## Openings (Core)

| Class | Why it exists | Important members |
|-------|---------------|-------------------|
| `OpeningDefinition`, `OpeningDefinitionRegistry` | Kinds as data, extensible without new classes | `CreateDefault(doorH, windowH, sill, openingH)`, `Find(blockName, layer)` |
| `OpeningMarker` | The raw marker before interpretation | `Outline`, `Center`, `HingePoints`, `Attributes` |
| `OpeningRegionFilter` | Jamb lines must not create walls or gaps | `RemoveLinesInside(lines, markers, out removed)` |
| `OpeningWallMatcher` | Each marker on exactly one wall | `TryMatch(marker, walls, out placement, issues)` |
| `OpeningAttributeParser` | Centimetre attributes with safe defaults | `Parse(marker, issues)` |
| `OpeningInterpreter` | Markers → openings on the final walls | `Interpret(markers, walls)`: match, parse, handing, overlaps, ids |
| `UnmarkedGapReporter` | Notice forgotten doors and windows | `Report(openGaps, walls, columns)` |
| `OpeningIssue` | Errors and warnings with a DXF location | `Error(...)`, `Warning(...)` |
| `OpeningCodeSummary` | Know the codes of a drawing before mapping | `Build(openings)` |

## Pipeline and simulation

| Class | Why it exists | Important members |
|-------|---------------|-------------------|
| `CenterLinePipeline` | The whole drawing → model computation in one place | `Analyze(path)`, `AnalyzeDrawing(path, placement)` (no file written) |
| `DxfSimulationWriter` (DXF source) | Check results in any DXF viewer, without Revit | `Write(drawing, output)`: `WALL-CENTERLINE`, `WALL-SOLID`, `COLUMN-SIM`, `OPENING-SIM` |

## Host-independent building API

| Class | Why it exists | Important members |
|-------|---------------|-------------------|
| `ImportSessionOptions` | The import policy in one object | levels, default height, wall type per thickness, default column type |
| `ElementPlacement` | Base level, offset, top level or height, shared by all elements | |
| `WallCreationRequestFactory` | Footprints → wall requests | `FromWallSolids`, `WallIdForIndex` |
| `ColumnCreationRequestFactory` | Column sections → requests, classified | `FromColumnModels`: circular / rectangular (also rotated) / freeform |
| `OpeningCreationRequestFactory` | Openings → requests with Revit type and host wall | `FromOpeningModels` |
| `FloorCreationRequestFactory` | Checked slabs and finishes → requests with heights and layers | `FromInterpretation` |
| `*CreationValidator` | Business rules before anything reaches a host | `Validate(request)` |
| `OpeningTypeMap`, `OpeningTypeMapFile`, `OpeningTypeMapRows` | `TYPE` code → Revit type, from the UI or a file | `Resolve(category, code)`, `Read`, `Write`, `Build`, `Unmapped` |
| `BuildingModelService` | Validate and forward to the host creators | `CreateWalls`, `CreateColumns`, `CreateOpenings(requests, hostWallIds)`, `CreateFloors` |
| `IWallCreator`, `IColumnCreator`, `IOpeningCreator`, `IFloorCreator` | Hosts are interchangeable | implemented by in-memory and Revit creators |
| `InMemoryBuildingModel` and in-memory creators | Test the whole flow without Revit | `Walls`, `Columns`, `Openings`, `Floors` |
| `ServiceCollectionExtensions` | Dependency injection registration | `AddPlan2BIMCore`, `AddPlan2BIMBuildingInMemory` |

## Revit decisions without the API (unit-tested)

| Class | Why it exists | Important members |
|-------|---------------|-------------------|
| `LengthUnitConverter` | Millimetres ↔ Revit feet | `MmToFeet`, `FeetToMm` |
| `WallCreateArgsMapper`, `ColumnCreateArgsMapper`, `PlacementCreateArgsMapper`, `OpeningCreateArgsMapper`, `FloorCreateArgsMapper`, `RevitElementCreatePlanner` | The exact values sent to Revit, testable | `Map`, `PlanWall`, `PlanColumn` |
| `LevelMatchPlanner` | Level by name, else the lowest | `Plan(candidates, name, out error)` |
| `WallTypeMatchPlanner`, `ColumnTypeMatchPlanner` | Type name → family with matching size → duplicate | `Plan(...)`, `BuildUniqueName(...)` |
| `LibraryFileSearch`, `RoundColumnFamilyLocator` | Find family files, English metric first | `FindFirst`, `Find` |
| `FreeformColumnFamilyNaming` | One family per shape | `FamilyName(outline)` |
| `OpeningOrientationPlanner`, `OpeningOrientationConvention` | Door and window flips for any family, one convention per category | `NeedsFacingFlip`, `NeedsHandFlip`, `ConventionFor` |
| `OpeningTypeKey` | Parse `Family::Type` keys | `TryParse`, `Format`, `Matches` |
| `FloorTypeNaming` | One floor type per layers and template | `LayerName(type)`, `Name(layerName, templateName)` |

## Writing to Revit

| Class | Why it exists | Important members |
|-------|---------------|-------------------|
| `IRevitDocumentContext`, `NullRevitDocumentContext` | Creators work with or without a document | `CreateBasicWall`, `CreateColumn`, `CreateOpening`, `CreateFloor` |
| `RevitApiDocumentContext` | Facade over the writers; runs the import batch and notifies its participants | the create methods, `BeginBatch(name)` |
| `RevitWallWriter`, `RevitColumnWriter`, `RevitColumnSolidWriter`, `RevitOpeningWriter`, `RevitFloorWriter` | One writer per kind of element; the opening writer defers door and window flips to the end of the batch (`IRevitBatchParticipant`) | `Create`, `BeforeCommit` |
| `RevitLevelResolver`, `RevitWallTypeResolver`, `RevitColumnTypeResolver`, `RevitOpeningTypeResolver`, `RevitFloorTypeResolver` | Levels and types, created when missing, cached | `TryResolve`, `Resolve` |
| `RevitColumnPlacement` | Column level constraints | `TryApplyHeight` |
| `RevitFreeformColumnFamilyBuilder` | Level-bound families for freeform sections | `GetOrCreate(profile, out error)` |
| `RevitWallCreator`, `RevitColumnCreator`, `RevitOpeningCreator`, `RevitFloorCreator` | Building API → document context | `CreateWall`, `CreateColumn`, `CreateOpening`, `CreateFloor` |
| `RevitImportBatch`, `RevitChangeScope`, `RevitBatchFailureHandler` | Fast, single-undo import that survives failing elements | `Regenerate`, `Commit`, `Start`, `PreprocessFailures` |
| `RevitWarningLog`, `RevitWarningGroup` | Keeps the warnings Revit raises at commit, so overlaps (a drawing imported twice) reach the summary | `Add`, `Groups`, `RevitBatchResult.HasOverlaps` |
| `IImportModule`, `ImportCoordinator`, `ImportModuleCatalog` | One kind of element per module; the flow, the settings check boxes and the summary work with any module | `Plan`, `Create`, `CountInDrawing`, `WithCommitOutcome` |

## User interface (add-in)

| Class | Why it exists | Important members |
|-------|---------------|-------------------|
| `Plan2BIMApplication` | Ribbon tab with themed icons | `OnStartup` |
| `ImportDrawingCommand` | The import: drawing → analysis → settings → requests → batch → summary | `Execute` |
| `SettingsCommand`, `AboutCommand` | The default settings of every import; about box | `Execute` |
| `ImportSettingsForm` | Categories to import, levels, column modes, DXF summary, one page per kind of element | `IncludedCategoryKeys`, `SkipExisting`, `SelectedBaseLevelName`, … |
| `PagedSettingsForm`, `SettingsNavigationButton`, `SettingsTheme`, `ImportSettingsPage` | Dialog frame with page navigation, no Revit dependency; the pages and their categories | `AddPage`, `SetPageTop`, `AddToPage`, `ShowPage` |
| `OpeningTypeMapEditor` | Map DXF codes to Revit types, default heights, on the doors and windows page | right-click type menu, load/save file, `TryReadMap` |
| `ImportSettings`, `ImportSelectionSettings`, `ColumnImportSettings`, `OpeningImportSettings`, `FloorImportSettings` | The choices of an import, starting from the default settings; turn them into module options | `Session`, `LoadDefaults`, `Apply`, `ToDefaults`, `ToOptions()` |
| `UserDefaults` | The default settings as a JSON file on the computer (`%APPDATA%\Plan2BIM\UserDefaults.json`) | `Read`, `Write` |
| `ProblemList`, `ChecklistStatus`, `IChecklistItem`, `ICategoryChecklist` | Live checks of the import settings: errors block the import, warnings say what is left out | `Check`, `StatusOf`, `SetItems` |
| `ImportSummaryForm` | The result of the import, with Keep and Back (undo and return to the settings) | `SummaryText`, `offerBack` |
| `IImportSettingsSection`, `LevelSettingsSection`, `ColumnSettingsSection`, `FloorSettingsSection`, `OpeningSettingsSection` | One part of the settings dialog each; the dialog arranges them | `CreateControls`, `Refresh`, `Confirm`, `Save` |
