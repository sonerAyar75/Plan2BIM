# Architecture {#architecture}

## Layers

The solution separates *what* is imported (host-independent core) from *how* it is created in a
host application (adapter), and both from *where* the drawing comes from (drawing sources).
Revit is only referenced by the add-in; netDxf and ACadSharp only by their sources.

```
Plan2BIM.App / Plan2BIM.Console        Plan2BIM.Addin (Revit 2025)
              │                                   │  compiles Plan2BIM.Revit sources
              ▼                                   ▼  with REVIT_API_AVAILABLE
        Plan2BIM.Core  ◄─────────────────  Plan2BIM.Revit
   Drawings · Walls · Columns              Walls · Columns · Openings · Import · Common
   Openings · Floors · Import              planners (API-free) · writers · type resolvers
   Pipeline · Geometry · InMemory
              ▲
              │  PlanDrawing
   Plan2BIM.Sources.Dxf (netDxf) · Plan2BIM.Sources.Dwg (ACadSharp)
   referenced by the App, the Console and the Addin, which give them to DrawingReader
```

## Drawing sources

The readers never see a CAD library. A source (`IDrawingSource`) turns one kind of file into the
core's drawing model, `PlanDrawing`: layers and model-space entities (`DrawingLine`, `DrawingArc`,
`DrawingCircle`, `DrawingPolyline`, `DrawingText`, `DrawingBlockReference` with its `DrawingBlock`)
in world millimetres seen from above. Whatever is particular to a format is resolved there:
coordinates stored in an entity's own system, the name of a stretched dynamic block, formatting
codes of multiline text.

| Assembly | Source | Library |
|----------|--------|---------|
| `Plan2BIM.Sources.Dxf` | `DxfDrawingSource`, plus `DxfDrawingWriter` and `DxfSimulationWriter` to write DXF | netDxf |
| `Plan2BIM.Sources.Dwg` | `DwgDrawingSource` | ACadSharp |

The host chooses the sources and gives them to `DrawingReader`, which picks one by the file's
extension, checks the path and leaves out hidden layers: the add-in sets `DrawingReader.Default`
at start-up, the console registers a `DrawingReader` for DI, the tests set it in a module
initializer. Placing a linked drawing (`PlanDrawing.Place`) and the layer map (`DrawingLayerMapping`)
then work on the model. A new format, or another library for one, is a new source; nothing else
changes. DXF and DWG are the sources today; the structure is meant for more, IFC for example. A
format of drawn lines plugs in as one more `IDrawingSource` given to `DrawingReader` by the host.
A format that already holds building elements, such as IFC, is better read into the creation
requests (`WallCreationRequest`, ...) directly than drawn into lines and interpreted again: that
would be a second kind of input next to `PlanDrawing`, using the same validation and the same
host creators.

The core is organised **by feature**: every kind of element keeps everything it needs in its own
folder and namespace, from the layer or block rule to the import module. Shared parts have their
own folders. Folders and namespaces match, and every file holds one type.

| Namespace | Responsibility |
|-----------|----------------|
| `Plan2BIM.Core.Walls` | Wall layer rule, line classification, face pairing, centerlines, junctions, bridging, footprints, wall requests and validation, `IWallCreator`, `WallImportModule` |
| `Plan2BIM.Core.Columns` | Column layer rule, `ColumnReader`, column models, requests and validation, `IColumnCreator`, `ColumnImportModule` |
| `Plan2BIM.Core.Openings` | Door, window and opening definitions (block rules), marker reading, wall matching, hinge interpretation, type map, requests and validation, `IOpeningCreator`, `OpeningImportModule` |
| `Plan2BIM.Core.Import` | The modular import (`IImportModule`, `ImportCoordinator`), session options, placement, elements already in the model, `BuildingModelService` |
| `Plan2BIM.Core.Drawings` | The drawing model (`PlanDrawing` and its entities), `IDrawingSource`, `DrawingReader` |
| `Plan2BIM.Core.Pipeline` | Extracting lines and curves from the drawing, the analysis pipeline and its result (`AnalyzedDrawing`) |
| `Plan2BIM.Core.Geometry` | Pure 2D algorithms shared by the features: segments, overlaps, intersections, polygons, tolerances |
| `Plan2BIM.Core.InMemory` | In-memory host used by tests and simulations |
| `Plan2BIM.Core.Composition` | Dependency injection registrations |
| `Plan2BIM.Revit.Walls` / `.Columns` / `.Openings` | Revit side of each feature: argument mappers, API-free type planners, writers, type resolvers, the `I…Creator` adapters |
| `Plan2BIM.Revit.Import` | The import batch (unit of work), its failure handler, the Revit warning log, the reader of elements already in the model |
| `Plan2BIM.Revit.Common` | The document context facade, the level resolver, unit conversion, placement, sub-transactions, parameter helpers |
| `Plan2BIM.Addin` | Ribbon application, commands, settings dialog, module catalog |

A new kind of element (for example floors) is a new feature folder; see @ref import_modules.

## Design principles

- **Host independence.** The core never references Revit. Walls and columns are described by
  `WallCreationRequest` and `ColumnCreationRequest` (millimetres) and created through the
  `IWallCreator` / `IColumnCreator` interfaces.
- **Testable decisions.** Every decision that does not need the Revit API is made by an API-free
  class: unit conversion (`LengthUnitConverter`), argument mapping (`WallCreateArgsMapper`,
  `ColumnCreateArgsMapper`), level and type selection (`LevelMatchPlanner`, `WallTypeMatchPlanner`,
  `ColumnTypeMatchPlanner`), family file search (`LibraryFileSearch`, `RoundColumnFamilyLocator`)
  and freeform family naming (`FreeformColumnFamilyNaming`). Only the writers (`RevitWallWriter`,
  `RevitColumnWriter`, `RevitColumnSolidWriter`, `RevitOpeningWriter`), the resolvers (`RevitLevelResolver`,
  `RevitWallTypeResolver`, `RevitColumnTypeResolver`, `RevitOpeningTypeResolver`), `RevitColumnPlacement`
  and `RevitFreeformColumnFamilyBuilder` call the API.
- **Composition over inheritance.** There is no class hierarchy; types are `sealed` and collaborate
  through constructor injection. Parameterless constructors create default collaborators for
  simple callers; `ServiceCollectionExtensions.AddPlan2BIMCore` registers everything for DI.
- **No silent side effects.** `CenterLinePipeline` never writes files; the simulation DXF is
  written by `DxfSimulationWriter` when the console or the desktop app asks for it.

## Key types and relationships

```
«interface» IWallCreator                   «interface» IColumnCreator
    ├── InMemoryWallCreator                    ├── InMemoryColumnCreator
    └── RevitWallCreator ─┐                    └── RevitColumnCreator ─┐
                          └──► IRevitDocumentContext ◄─────────────────┘
                                   ├── RevitApiDocumentContext (real document, a facade)
                                   │      ├── RevitWallWriter    ── RevitWallTypeResolver
                                   │      ├── RevitColumnWriter  ── RevitColumnTypeResolver, RevitColumnSolidWriter
                                   │      ├── RevitOpeningWriter ── RevitOpeningTypeResolver (batch participant)
                                   │      └── RevitLevelResolver (shared)
                                   └── NullRevitDocumentContext (no document)

BuildingModelService  uses → IWallCreator, IColumnCreator, WallCreationValidator, ColumnCreationValidator
BuildingExportFromDrawing uses → BuildingModelService, WallCreationRequestFactory,
                             ColumnCreationRequestFactory, ColumnReader
WallCreationRequest   has  → WallTypeProperties, ElementPlacement
ColumnCreationRequest has  → ColumnTypeProperties, ElementPlacement, plan rotation
```

## Data flow

```
PlanDrawing (from a drawing source)
  → PlanLineModel → ClassifiedLine → WallFacePair → WallModel
  → LineSegment2D (centerlines) → WallSolid2D → WallCreationRequest → WallCreateArgs → Revit Wall
  → ColumnModel → ColumnCreationRequest → ColumnCreateArgs → Revit column / DirectShape
  → WallCreationResult / ColumnCreationResult
```

See @ref pipeline for the geometry stages and @ref columns for column creation.
