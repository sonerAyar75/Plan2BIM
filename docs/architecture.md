# Architecture {#architecture}

## Layers

The solution separates *what* is imported (host-independent core) from *how* it is created in a
host application (adapter), and both from *where* the drawing comes from (drawing sources).
Revit is only referenced by the add-in; netDxf and ACadSharp only by their sources.

\dot
digraph projects {
  rankdir=BT;
  node [shape=box, style="rounded,filled", fillcolor="#f4f6f8", color="#8a96a3", fontname="Helvetica", fontsize=10];
  edge [color="#5f6b78", fontname="Helvetica", fontsize=9];
  core  [label="Plan2BIM.Core\nDrawings · Walls · Columns · Openings\nFloors · Import · Pipeline · Geometry · InMemory", fillcolor="#e3eefb"];
  revit [label="Plan2BIM.Revit\nplanners (API-free) · writers · type resolvers"];
  addin [label="Plan2BIM.Addin (Revit 2025)\ncompiles the Plan2BIM.Revit sources\nwith REVIT_API_AVAILABLE"];
  tools [label="Plan2BIM.App · Plan2BIM.Console"];
  dxf   [label="Plan2BIM.Sources.Dxf\n(netDxf)"];
  dwg   [label="Plan2BIM.Sources.Dwg\n(ACadSharp)"];
  revit -> core;
  addin -> revit;
  addin -> core;
  tools -> core;
  dxf -> core [label=" PlanDrawing"];
  dwg -> core [label=" PlanDrawing"];
  addin -> dxf [style=dashed, label=" gives to\n DrawingReader"];
  addin -> dwg [style=dashed];
  tools -> dxf [style=dashed];
  tools -> dwg [style=dashed];
}
\enddot

An arrow points to the assembly that is referenced; a dashed arrow means the host gives the
sources to `DrawingReader`.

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
| `Plan2BIM.Core.Walls` | Wall layer rule, line classification, face pairing, centre lines, junctions, bridging, footprints, wall requests and validation, `IWallCreator`, `WallImportModule` |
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

\dot
digraph keytypes {
  rankdir=LR;
  node [shape=box, style="rounded,filled", fillcolor="#f4f6f8", color="#8a96a3", fontname="Helvetica", fontsize=10];
  edge [color="#5f6b78", fontname="Helvetica", fontsize=9];
  iwall [label="«interface»\nIWallCreator", fillcolor="#e3eefb"];
  icol  [label="«interface»\nIColumnCreator", fillcolor="#e3eefb"];
  ictx  [label="«interface»\nIRevitDocumentContext", fillcolor="#e3eefb"];
  memw [label="InMemoryWallCreator"]; memc [label="InMemoryColumnCreator"];
  rw [label="RevitWallCreator"]; rc [label="RevitColumnCreator"];
  api [label="RevitApiDocumentContext\n(real document, a facade)"];
  nul [label="NullRevitDocumentContext\n(no document)"];
  ww [label="RevitWallWriter\n+ RevitWallTypeResolver"];
  cw [label="RevitColumnWriter\n+ RevitColumnTypeResolver, RevitColumnSolidWriter"];
  ow [label="RevitOpeningWriter\n+ RevitOpeningTypeResolver (batch participant)"];
  fw [label="RevitFloorWriter\n+ RevitFloorTypeResolver"];
  lv [label="RevitLevelResolver (shared)"];
  svc [label="BuildingModelService"];
  memw -> iwall [arrowhead=empty]; rw -> iwall [arrowhead=empty];
  memc -> icol [arrowhead=empty]; rc -> icol [arrowhead=empty];
  rw -> ictx; rc -> ictx;
  api -> ictx [arrowhead=empty]; nul -> ictx [arrowhead=empty];
  api -> ww; api -> cw; api -> ow; api -> fw; api -> lv;
  svc -> iwall [label=" uses"]; svc -> icol [label=" uses"];
}
\enddot

| Type | Uses or holds |
|------|---------------|
| `BuildingModelService` | `IWallCreator`, `IColumnCreator`, `WallCreationValidator`, `ColumnCreationValidator` |
| `BuildingExportFromDrawing` | `BuildingModelService`, `WallCreationRequestFactory`, `ColumnCreationRequestFactory`, `ColumnReader` |
| `WallCreationRequest` | `WallTypeProperties`, `ElementPlacement` |
| `ColumnCreationRequest` | `ColumnTypeProperties`, `ElementPlacement`, plan rotation |

A hollow arrow means *implements*; a plain arrow means *uses*.

## Data flow

\dot
digraph dataflow {
  rankdir=LR;
  node [shape=box, style="rounded,filled", fillcolor="#f4f6f8", color="#8a96a3", fontname="Helvetica", fontsize=10];
  edge [color="#5f6b78"];
  drawing [label="PlanDrawing\n(from a drawing source)", fillcolor="#e3eefb"];
  lines [label="PlanLineModel"]; cls [label="ClassifiedLine"]; pair [label="WallFacePair"]; model [label="WallModel"];
  center [label="LineSegment2D\n(centre lines)"]; solid [label="WallSolid2D"]; wreq [label="WallCreationRequest"];
  wargs [label="WallCreateArgs"]; wall [label="Revit Wall", fillcolor="#e6f4ea"];
  cmod [label="ColumnModel"]; creq [label="ColumnCreationRequest"]; cargs [label="ColumnCreateArgs"];
  col [label="Revit column\nor DirectShape", fillcolor="#e6f4ea"];
  res [label="WallCreationResult\nColumnCreationResult"];
  drawing -> lines -> cls -> pair -> model -> center -> solid -> wreq -> wargs -> wall;
  drawing -> cmod -> creq -> cargs -> col;
  wall -> res; col -> res;
}
\enddot

See @ref pipeline for the geometry stages and @ref columns for column creation.
