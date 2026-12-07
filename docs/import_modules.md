# Import modules {#import_modules}

[TOC]

Every kind of building element the import creates is an **import module** (`IImportModule`):
walls, floors, columns and openings today, rooms or roofs later. The import flow, the category
check boxes of the settings dialog and the import summary work with every module the same way, so
a new kind of element does not touch them.

## The parts

| Type | Project | Role |
|------|---------|------|
| `IImportModule` | Core | One kind of element: its categories, its place in the import, planning and creation |
| `ImportCategory`, `ImportCategories` | Core | A check box of the settings dialog (`Walls`, `Doors`, ...); a module offers one or more |
| `ImportCoordinator` | Core | Orders the modules, lets them plan, then create, and regenerates the model where asked |
| `AnalyzedDrawing` | Core | The input of the modules: the loaded DXF document and the analysis of walls, columns and openings |
| `LayerRules` | Core | Which layers hold wall faces and columns; data, so another office standard is another set of rules |
| `ImportPlanContext` | Core | What a module needs to plan: the drawing, the session options, the elements already in the model, the chosen categories, the module options |
| `ImportBag` | Core | Typed values: module options set by the host, and data a module hands to later modules |
| `ImportModuleResult`, `ImportEntry`, `ImportReportSection`, `ImportReportSeverity` | Core | What a module created, failed to create and wants to report (information, warning or error) |
| `ImportModuleCatalog` | Add-in | The modules of the add-in, wired to the Revit creators |

Modules are host-independent: they create through `BuildingModelService` and the creator
interfaces, so the whole flow runs in tests with the in-memory creators (`ImportCoordinatorTests`).

## The flow

\dot
digraph modules {
  rankdir=TB;
  node [shape=box, style="rounded,filled", fillcolor="#f4f6f8", color="#8a96a3", fontname="Helvetica", fontsize=10];
  edge [color="#5f6b78", fontname="Helvetica", fontsize=9];
  catalog [label="ImportModuleCatalog.Create(context)"];
  coord [label="ImportCoordinator\n(modules ordered by Order)", fillcolor="#e3eefb"];
  dialog [label="Settings dialog"];
  plan [label="Plan: every module, in order\nrequests · elements already in the model · ImportBag values"];
  create [label="Create: every module, in order, inside RevitImportBatch\nRegenerate after the RegenerateAfter modules"];
  commit [label="Commit"];
  result [label="ImportModuleResult.WithCommitOutcome\n(removed elements, notes)"];
  summary [label="Summary"];
  catalog -> coord;
  coord -> dialog [label=" categories and counts\n (Categories, CountInDrawing)"];
  dialog -> plan [label=" chosen categories\n and options"];
  plan -> create -> commit -> result -> summary;
}
\enddot

| Module | Order | Categories | Provides | Uses |
|--------|-------|------------|----------|------|
| `WallImportModule` | 100 | Walls | `HostWallMap` (walls created now or already in the model) | |
| `ColumnImportModule` | 200 | Columns | | `ColumnImportOptions` |
| `FloorImportModule` | 250 | Slabs, Floor finishes | issue sections and room finishes in the summary | `FloorImportOptions`, the rooms of the host (`IRoomHost`) |
| `OpeningImportModule` | 300 | Doors, Windows, Empty openings | marker sections in the summary | `HostWallMap`, `OpeningImportOptions` |

`Plan` is called for every module, also when none of its categories is chosen: the wall module
then creates nothing but still finds the walls already in the model, so doors and windows can be
imported alone.

## Adding a module

The floor module (@ref floors) was added this way; the steps below use it as the example:

1. **Read and interpret** the DXF entities in a `Core/Floors` folder: a layer rule (like
   `ColumnLayerRule`, with the names as data), a reader and a model (like `ColumnReader` and
   `ColumnModel`). The reader reads `AnalyzedDrawing.Document`, so the analysis
   (`CenterLinePipeline`) does not change. Only elements that depend on the wall analysis
   (bridged gaps, wall footprints) belong in the analysis itself.
2. **Request and creator**: a creation request, a validator, an `IFloorCreator` interface with an
   in-memory implementation, and the Revit side in `Plan2BIM.Revit/Floors`: an argument mapper,
   a type resolver, a writer and the `RevitFloorCreator` adapter, built by `RevitApiDocumentContext`
   (a writer that defers work to the end of the batch implements `IRevitBatchParticipant`).
3. **Module**: a class implementing `IImportModule` with its category (`new ImportCategory("floors",
   "Floors")`), an `Order` (after the walls, for example 150), `CountInDrawing`, `Plan` (build the
   requests, use `ExistingElementMatcher` to skip floors already in the model) and `Create`.
4. **Settings**, when the module has options: a `FloorImportSettings` class in Core with a
   `ToOptions()` method (like `ColumnImportSettings`), a property on `ImportSettings`, and an
   `IImportSettingsSection` in the add-in (like `ColumnSettingsSection`) that names its page of the
   dialog (`Page`), builds its group boxes, disables them when floors are not chosen, checks the
   choices and stores them. A new kind of element gets its page in `ImportSettingsPage` with its
   categories; a category no page lists is shown on *General*.
5. **Register** the module in `ImportModuleCatalog.Create`, its section in
   `ImportModuleCatalog.CreateSettingsSections` and its options in
   `ImportModuleCatalog.CreateModuleOptions`.
6. **Test** it with `ImportCoordinator` and the in-memory creator, and its settings with `ToOptions`.

The settings dialog shows its check box with the count found in the DXF, the choice is remembered
for the session (`ImportSelectionSettings`, by category key), and the summary lists what it
created, what failed and its notes. Module options reach the module through
`ImportPlanContext.Options`.

A drawing of another kind (for example a section for roofs by extrusion) is a separate command on
the ribbon with its own analysis, but it can reuse the coordinator and the module pattern.
