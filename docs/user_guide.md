# User guide

**Contents**

- [The idea](#the-idea)
- [1. Preparing the drawing in AutoCAD](#1-preparing-the-drawing-in-autocad)
  - [General](#general)
  - [Drawing units](#drawing-units)
  - [Walls](#walls)
  - [Columns](#columns)
  - [Floors](#floors)
  - [Doors, windows and openings](#doors-windows-and-openings)
- [2. Importing into Revit](#2-importing-into-revit)
  - [Before you start](#before-you-start)
  - [Step by step](#step-by-step)
  - [Default settings](#default-settings)
  - [Importing a linked DWG](#importing-a-linked-dwg)
  - [Drawings on your own layer names](#drawings-on-your-own-layer-names)
  - [Importing an updated drawing](#importing-an-updated-drawing)
  - [Rooms left behind](#rooms-left-behind)
  - [Door and window types](#door-and-window-types)
  - [Saving and loading the type map](#saving-and-loading-the-type-map)
- [3. The import summary](#3-the-import-summary)
- [4. Checklist](#4-checklist)


This guide is for the people who prepare drawings in AutoCAD and import them into Revit. It
explains how to draw walls, floors, columns, doors, windows and openings so that Plan2BIM recognises
them, how to run the import and how to read the summary. The other pages of this documentation
describe how the program works inside.

## The idea

You draw the plan in AutoCAD, where drawing is fast, and Plan2BIM builds the Revit model from
it: walls, slabs and floor finishes, columns, doors, windows and wall openings, on the levels you
choose. The program never guesses: an element is created only when the drawing follows the rules
below, and everything
that does not fit is listed in the summary with its drawing coordinates.

## 1. Preparing the drawing in AutoCAD

`Samples/SampleRooms.dxf` is a small flat drawn by these rules, with every layer, block and
attribute below; open it next to this guide, or import it to try the add-in.

To start a drawing of your own, open `Samples/Plan2BIM-Template.dxf`: it has every layer the
add-in reads, with a colour and a description, and the `door`, `window`, `opening` and `level`
blocks ready to insert, and a small flat drawn by these rules, with a bordered bedroom on
`FLOOR-ZONE`. Its legend is on `NOTES` and is not imported. Copy the layers and blocks
into your drawing (DesignCenter, or insert the template as a block and explode it), or draw in the
template and save it under another name. Add layers by the same rules (`WALL-<cm>`,
`FLOOR-FINISH-<code>-<cm>`); the blocks can be redrawn as long as they keep their rectangle, hinge
circle and attributes.

**DXF or DWG.** The import reads a DXF, or a DWG saved by AutoCAD directly: choose either in the
file dialog. A DWG is read the same way as the same drawing saved as DXF. The import reads lines,
arcs, circles, polylines, texts and blocks; anything else in a DWG (hatches, dimensions, ...) is
left out, and the first lines of the summary say which kinds and how many.

DXF and DWG are the formats read today. Each format is read by its own *drawing source*, separate
from the rules that turn the drawing into walls, columns, floors and openings, so another format
(IFC, for example) can be added later as another source without changing how the drawing is
interpreted.

### General

| Rule | Detail |
|------|--------|
| Units | Any length unit; millimetres or centimetres are usual. Plan2BIM measures the real unit from the wall layers (`WALL-20` faces 200 mm apart in millimetres, 20 in centimetres), else takes the unit the file declares (`INSUNITS`), else millimetres. See *Drawing units* below. |
| Space | Model space |
| File | **DWG** as saved by AutoCAD, or **DXF** (AutoCAD 2000 to 2018 formats; *AutoCAD 2018 DXF* is the newest, also used by AutoCAD 2019 and later). Both are read directly; there is no need to convert a DWG. |
| One storey per file | All elements of the file are placed on the same level |
| Hidden layers | Layers switched **off** or **frozen** are not read: hide what should not reach Revit, or everything but walls, columns, doors, windows and floors to keep a large drawing fast |

### Drawing units

The unit a drawing declares (`INSUNITS`, *Drawing Units* in AutoCAD) is often left at the
template's value, so Plan2BIM does not trust it alone. It measures the distance between the
faces of the walls: on `WALL-20` they are 200 apart in a drawing in millimetres, 20 in one in
centimetres, 0.2 in one in metres. The drawing is read in the unit the walls match; without walls,
in the unit the file declares; without either, in millimetres. It is then scaled to millimetres,
so a plan in centimetres gives walls of the right size.

The **Drawing Units** group on the General page of the settings shows what was found: the unit
the walls match and the unit the file declares, in red when they disagree. *Automatic* follows the
walls; choose a unit there to read the drawing in it instead (the drawing is read again). The
summary starts with the unit used and where it came from.

Block attributes such as `HEIGHT` and `SILL_HEIGHT` are always centimetres, whatever the
drawing's unit.

### Walls

Draw both faces of every wall as `LINE` entities on a layer that carries the wall thickness in
centimetres:

| Layer | Thickness |
|-------|-----------|
| `WALL-10` | 100 mm |
| `WALL-12.5` or `WALL-12,5` | 125 mm |
| `WALL-15` | 150 mm |
| `WALL-20` | 200 mm |
| `WALL-25` | 250 mm |

- The two faces of a wall must be parallel and exactly the thickness apart (±1 mm), on the same layer.
- Lines and polylines both work; a polyline's straight segments count as lines.
- Corners (L) and T junctions are found automatically; you do not need to draw the centreline.
- A wall may have a niche or a pocket on one side: as long as the other face continues, the wall
  continues.
- If **both** faces stop (a gap in the wall), the wall is interrupted. Mark every door, window
  and opening with its block (see below); unmarked gaps stay open and are reported as warnings.
- Jamb lines (the short lines that close the wall at a door or window) may stay in the drawing:
  inside a door, window or opening block they are ignored.
- When the same face line could pair with two different lines, the program does not choose; the
  wall is skipped and reported as an *ambiguous face pair*.

**Curved walls** are drawn the same way: both faces as **concentric arcs** on the wall layer (`ARC`
entities or the arc segments of a polyline), their radii the layer's thickness apart; a round
room is two concentric **circles**. The wall runs where both faces are drawn, along the arc between
them, and joins the straight walls at its ends when their centre lines meet there (a straight
face continuing into an arc does). An arc without its pair is reported (*Wall arcs ignored*);
ellipses and splines are not read, so convert them to arcs. Doors and windows in curved walls are
not imported yet.

### Columns

Draw each column as a **closed** polyline or a circle on a layer `COLUMN`, `COLUMNS` or `COLUMN-*`.

| Section | Revit result |
|---------|--------------|
| Rectangle (also rotated) | Rectangular column of the right width and depth, rotated as drawn |
| Circle | Circular column (see the *Circular columns* options) |
| Any other closed shape | Freeform column, built as a column family (or a solid) |

Very small sections are ignored (circles under 10 mm radius, sections under 100 mm²); columns
smaller than 50 mm per side or 25 mm radius are rejected.

### Floors

Draw each floor as a **closed** polyline (arcs are kept) or a circle:

| Layer | Revit result |
|-------|--------------|
| `FLOOR-STRUCTURAL-15` | Structural slab, 15 cm thick |
| `FLOOR-FINISH-CARPET-2` | Screed and a 2 cm carpet finish, as one floor |

A finish can also be given to a whole room without drawing its outline: put a **text** on the
finish layer inside the room, for example `Living room` on `FLOOR-FINISH-CARPET-2`. The import
places Revit rooms between the walls, lays the finish over the room and names the room after the
text (its *Floor Finish* is the code). The rooms it places are numbered by storey, in reading
order from the top left of the plan: 101, 102, ... on the first storey, 201, ... on the second,
B101, ... in the first basement; rooms already in the project keep their numbers. For an open
kitchen and living room, draw the dividing line on `ROOM-SEPARATION`; it is drawn in the floor
plan view of the level. A room with a drawn finish outline keeps it, so draw complex rooms, or
rooms with a special part, as outlines. The walls must be in the model or imported at the same
time.

**Areas without a room** (a landing outside the entrance, a terrace without walls) are drawn as a
closed polyline on their finish layer, for example `FLOOR-FINISH-CERAMIC-ANTISLIP-1`: such a drawn
finish needs no room. A text of the same finish in it (`Entrance landing`) names it: the floor's
*Comments* get the text, after the number and name of the room around it when there is one.

When a room has **parts with a finish of their own** (a light marble border around a parquet
middle on a dark marble floor), keep the room's label for its main finish and draw each part as
a closed polyline on `FLOOR-ZONE`, all parts on that one layer whatever their material. Put a
text on the part's finish layer inside each part: `Border` on `FLOOR-FINISH-MARBLE-3` between
the two outlines of the border, a text on `FLOOR-FINISH-PARQUET-2` in the middle. The main finish
is laid around the parts, each part around the parts inside it; all lie at the same finished
floor, each with its own screed. To change a part's material, move its text to another finish
layer. The room is not divided: it keeps one name, number and area, and its *Floor Finish* lists
all its finishes, largest first (`MARBLE / PARQUET`). Every finish floor of a room gets the room's
number and name in its *Comments*, a part also its own text (`103 Bedroom - Border`), so a floor
schedule grouped by *Comments* gives the areas of each room. Zone outlines lie inside one another
or apart, never crossing; keep a part at least a millimetre from the outline around it.

Every door and passage gets a **threshold**: screed and finish in the doorway, with the finish of
the room the door opens into. Thresholds have a type of their own (*Threshold CARPET 20 mm + …*),
so to make them all marble, select one in Revit, *Select All Instances* and change the type.

For a deliberate **level change** (steps up to a raised area, a bath a little lower), put a level
mark block on `FLOOR-LEVEL` in the area, with an attribute holding the level in metres: `±0.00`,
`+0.30`, `-0.02` (`±` only before zero: `±0.02` is not read). The level written most often is the finished floor of the storey; an area marked
`+0.30` lies 30 cm higher, its screed 30 cm thicker. Finishes of different thickness on the same
level need no mark. An area lowered so far that its finish no longer fits above the slab needs a
**slab step**: draw the outline of the lowered part inside the slab on the slab layer (for example
`FLOOR-STRUCTURAL-15`), where the slab changes level, usually under the wall axis or the door.
Write in it, on the slab layer, how far the slab drops, for example `-0.25` for a wet area whose
slab drops 25 cm for the pipes; its finish keeps the level of its level mark (`-0.02`) and the
screed fills the rest. Without that text the slab drops as far as the finished floor in the outline
(a terrace at `-0.15` gets a slab 15 cm lower). An outline with no level in it stays a hole (a
shaft). The summary lists the steps under *Slab steps*; a screed thicker than 15 cm is reported,
as it usually needs a lightweight fill.

A **raised floor** (a sculpture base, a stage) is drawn by where its materials end: every line is
the finished face of a material, and the thickness from its layer is measured back from it (down
from the top, in from a side). Draw the top's outline on its finish layer (for example
`FLOOR-FINISH-MARBLE-3`) with its label and a level mark (`+0.20`) in it; if the sides are clad,
the cladding's outer face on its layer (`FLOOR-FINISH-MARBLE-2`), 2 cm inside the top when the top
overhangs by 2 cm, or right on top of the top's outline when it does not. Inside, the body: a
`FLOOR-STRUCTURAL-<cm>` outline for concrete, a `FLOOR-FILL-<material>` outline for a fill (for
example `FLOOR-FILL-BRICK`), or nothing, and a fill is made 2 cm in from the cladding. The side
cladding becomes a slab edge in Revit; the summary lists the raised floors under *Raised floors*.

A **shower falling to its drain** is drawn on `FLOOR-SLOPE`: the shower's outline, the drain's
outline inside it (a circle for a point drain), and if you like the lines from the shower's corners
to the drain's corners. Put a level mark in the drain (`-0.01`); the shower's edges take the
bathroom's level, or a level mark in the shower outside the drain. The shower becomes a floor of
its own with the bathroom's finish (or a label in it) and a screed that thins towards the drain;
the summary lists the slopes under *Sloped floors* and warns below 1 % or above 3 %.

**Keep 5 mm off the walls.** A shower, a zone, a base or a slab step inside a room is cut out of
the room's finish as a hole, and Revit refuses a floor whose hole touches its outline. So draw
such an outline at least 5 mm inside the wall faces, also where it runs along a wall: a shower
between three walls is drawn 5 mm in from each of them.

A **ramp** is drawn on `FLOOR-RAMP`: its outline, one line in it from end to end (the running line,
as drawn with an arrow in plans) and a level mark at each end of that line (for example `-0.45` and
`±0.00`). The label on it gives its finish (or the room's). Under it, draw its slab on a slab layer
(it slopes with the ramp), or a `FLOOR-FILL-<material>` outline for a fill; a small ramp needs
nothing, its screed takes up the rise. Steeper than 8 % or narrower than 120 cm is reported;
steeper than 12 % is not made.

- The model follows the order of the site: slab, walls on the slab, then screed and finish
  between the walls. The storey level is the **top of the slab**; the finished floor lies the
  *storey build-up* (default 7 cm) above it. The screed fills the build-up under each finish
  (7 − 2 = 5 cm under the carpet), so rooms with different finishes keep one slab level.
- Draw the finishes **between the wall faces**: a finish that runs under a wall gives a warning.
- Doors stand on the finished floor and window sills are measured from it, so they are raised by
  the build-up. Under every door the wall is opened down to the slab, as on site; these openings
  are hidden in the existing views (in a view made later, hide them with *Hide in View* or turn off
  *Rectangular Straight Wall Opening* in Visibility/Graphics). A passage
  without a sill starts at the slab.
- With a **Top Constraint** level, walls end under the slab of the level above, so they do not run
  through it. When that level already has its slab in the model, the walls are attached to it
  (*Attach Top*); otherwise they end the *Slab Above* thickness of the *General* page under the
  level (by default the thickest slab of the drawing).
- An outline inside another one on the same layer is a hole (a shaft, a stair). Draw a shaft
  through slab and finish on both layers.
- Overlapping slabs or finishes, crossing outlines and finishes thicker than the build-up are not
  imported; thin screeds, finishes outside the slab and finishes under walls give a warning. See
  [Floors](floors.md).

### Doors, windows and openings

Every door, window and empty opening is marked with a block placed **in the wall**:

| Item | Requirement |
|------|-------------|
| Block name | `door`, `window` or `opening` (upper or lower case). Dynamic blocks are fine. |
| Rectangle | One closed polyline with 4 corners: the opening. Its long side lies along the wall, from jamb to jamb; its depth equals the wall thickness. |
| Hinge circle | Doors and windows: **one** circle (see below). Not needed for `opening`. |
| Attributes | `TYPE`, `HEIGHT`, `SILL_HEIGHT` (see below) |
| Placement | Any rotation, scale or mirroring. Stretch the dynamic block to the real width. |

The width of the opening is read from the rectangle as it is drawn (after stretching and scaling),
and the thickness is taken from the wall, so one block serves every width.

#### Attributes

| Attribute | Meaning | Unit | Default when missing |
|-----------|---------|------|----------------------|
| `TYPE` | Type code of the door or window, for example `1`, `2`, `D90`. All blocks with the same code become the same Revit type. | text | none |
| `HEIGHT` | Opening height | cm | door 210, window 150, opening 210 |
| `SILL_HEIGHT` | Height of the sill above the level (windows and openings) | cm | window 90, opening 0 |

The default heights can be changed for one import or in the default settings (see *Default
settings* below). A missing or invalid value is replaced by the default and listed as a warning.

**Why `TYPE`?** The code groups the doors and windows of the drawing into types. In Revit each
type is assigned a family type once (*door type 1 → single flush door, door type 2 → double
door, window type 3 → sliding window*). Single, double, sliding or multi-panel is therefore
decided by the Revit family, not by the block: one `door` block and one `window` block are
enough for every variant.

#### Hinge circle (doors and windows)

Put **one** circle in the block:

- on the **face of the wall the leaf opens to**,
- at the **end where the hinge is**.

The circle decides two things: which side the door or window opens to, and which end the hinge
is on. For a double or sliding family, place it at either end on the side it opens to (or, for a
sliding window, on the side of the sliding sash).

| Circle | Result |
|--------|--------|
| One circle at one end, on one face | Opening side and hinge end are applied |
| One circle exactly in the middle | Only the opening side is applied (warning) |
| One circle on the wall axis | Orientation left as Revit places it (warning) |
| No circle, or more than one | Orientation left as Revit places it (warning) |

If you switch the circle position with **visibility states** of a dynamic block (for example
`left-in`, `right-out`), only the visible circle counts; the state names are free.

#### Rules checked for each block

| Problem | Result |
|---------|--------|
| The block is not in exactly one wall | Not imported (error) |
| The block runs past the end of the wall | Not imported (error) |
| Two blocks overlap in the same wall | Neither is imported (error) |
| The rectangle depth differs from the wall thickness by more than 5 mm | Imported, warning |

## 2. Importing into Revit

### Before you start

- Open the Revit project.
- The levels you want to use must exist.
- Load the door and window families you want to use. Wall and column types are created
  automatically when a matching size does not exist.

### Step by step

1. **Plan2BIM** tab → **Import DXF/DWG** → choose the DXF or DWG file. The drawing is analysed; nothing
   is written yet.
2. The import settings open with your default settings already selected. The dialog has one
   page per kind of element; choose a page on the left (or press **Ctrl+Tab**). Under each page
   name you see what it will import. Each page lists its categories under **Import**, with the
   number found in the drawing; clear the ones you do not want. Lengths are shown in the units of
   the project.
   - **General**: **Base Constraint** and **Top Constraint** (a level, or *Unconnected* with an
     **Unconnected Height**), the **Slab Above** (with a top constraint: read from the floors of
     that level, or else from the slabs of the drawing), the **Drawing Units**, and whether to
     **skip elements that already exist in the model** (see *Importing an updated drawing* below);
   - **Layers**: what each layer without a Plan2BIM name is read as (see *Drawings on your own
     layer names* below);
   - **Walls and Columns**: *Walls* and *Columns*. **Circular Columns** can be a round column
     family (*Automatic* finds or loads one), DirectShape solids, square columns, or not imported.
     **Other Columns**: import freeform columns, and whether to create them as column families
     bound to the levels;
   - **Openings**: *Doors*, *Windows* and *Empty openings*; the **Default Heights** used when a
     block has no height attribute, and the **Door and Window Types** table, where every code of
     the drawing gets a Revit type (see below);
   - **Floors**: *Slabs* and *Floor finishes*; the floor build-up and the minimum screed
     thickness, the slab type, and for every finish code of the drawing the floor type its finish
     type is based on (its materials; the `*` row applies to codes without their own row). Floors
     are placed on the base level; the types (for example *CARPET 20 mm + screed 50 mm (Carpet)*)
     are created. The floor types made by earlier imports are not offered in these lists: each is
     based on another type, which is used instead. **Rooms and Thresholds**: whether room finish
     labels apply to whole rooms (available once there are walls), and the thresholds under doors
     with their finish (the finish of the room the door opens into, or one code such as `MARBLE`).

   The dialog opens just wide enough for its groups, which all end on the same line, and as high
   as its highest page; it can be resized or maximised, and a page scrolls when it does not fit.
3. Check the **error list** under the pages. The choices are checked while you make them: a page
   with a warning is amber in the navigation, a page with an error is red, and the list names
   each of them; click a line to open its page. An error (for example a layer that is not
   mapped) must be resolved before the import; a warning says what will be left out (for example
   doors whose code has no Revit type). The bar at the top shows the drawing: choose another
   link or file there, or reload the drawing after saving changes to it.
4. Optionally check **Save as defaults** to use these choices for every new import.
5. Click **Import**. All elements are created in one step, and the summary shows the result in
   the model. Click **Keep** to finish, or **Back** to undo the whole import and return to the
   settings, for example to change a choice and import again.

### Default settings

**Settings** on the ribbon opens the **Default Settings**: the choices every new import starts
from. They are stored on this computer (`%APPDATA%\Plan2BIM\UserDefaults.json`) and kept when
Revit is closed. They include the drawing units, the unconnected height, the categories checked by
default, *Skip existing*, the user layer map, the column options, the default opening heights,
the standard door and window types, and the floor options.

Choices that belong to one drawing or one project are made in the import only: the levels, the
layers of the drawing, and the Revit types of the door, window and finish codes. The Default
Settings therefore show:

- **General**: the unconnected height, the drawing units, the categories checked by default and
  *Skip existing*;
- **Layers**: the **User Layer Map**, a map file read for every import. **Choose File...** selects
  it, **Save As...** writes its rules to another file, **Clear** removes it. Its rules can be
  changed in the table; the changes are saved to the file;
- **Walls and Columns**: the column options and types;
- **Openings**: the default heights and the **Standard Door and Window Types**: a type map file
  and the default door and window types;
- **Floors**: the build-up, the minimum screed, the slab type, and the rooms and thresholds.

**Save** stores the defaults; the next import starts from them. The settings of an import can
also be stored as defaults with **Save as defaults** in the import dialog.

### Importing a linked DWG

A DWG (or DXF) linked into the project with **Insert → Link CAD** can be imported where the link
sits: moved and rotated like the link, on the link's level.

1. Link the drawing as usual and place it (move or rotate it if needed).
2. **Import DXF/DWG**. When the project has linked drawings, a first dialog lists them with their
   level and position; choose one, or **A DXF or DWG file on disk** to import a file at the project
   origin as before. If you select the link in the view before clicking **Import DXF/DWG**, it is
   used directly.
3. The settings dialog opens with the link's level as **Base Constraint**; continue as above.

Plan2BIM reads the linked file itself, not what Revit shows of it, so the file must still be at
the path of the link (the dialog shows *File not found* otherwise; reload the link from its new
place first). A drawing that was imported instead of linked cannot be read: Revit keeps no file
for it. A link that is mirrored, tilted or scaled is refused: mirror the drawing in AutoCAD
instead. The link must show the drawing at the size the elements get: **Import Units** in the
link's type properties must be the drawing's unit (*Centimeter* for a plan in centimetres; see
*Drawing units*), **Scale Factor** 1, and the instance unscaled. A link with another scale is
refused when it is chosen; one with other import units is shown in red on the General page and
refused after the settings, with what to change. The summary repeats these values.

Re-importing after moving the link creates the elements at the new place: the elements of the
earlier import are not moved with the link.

### Drawings on your own layer names

A drawing prepared on Plan2BIM layer names needs nothing here: the **Layers** page then says
*All layers use Plan2BIM names*. Mapping is a convenience for drawings on other names (an office
standard, a drawing from someone else) that you do not want to rename in AutoCAD.

The page lists every layer of the drawing that holds elements but has no Plan2BIM name, with
its number of elements. Right-click or double-click its **Read As** cell and choose what the
layer is: a Plan2BIM layer from the menu (`WALL-20`, `COLUMN`, `FLOOR-STRUCTURAL-20`, …), one you
enter with **Enter Another...** (for example `alcipan` as `WALL-12.5`), or **Ignore** for layers
such as notes or furniture that should not be imported. **Ignore Remaining** ignores every layer
not mapped yet; **Delete** clears a cell.

- Every listed layer must be mapped or ignored: an unmapped layer is an error and blocks the
  import, so no drawing is left out by mistake.
- An entered name must be one the import reads (`WALL-<cm>`, `COLUMN`, `FLOOR-STRUCTURAL-<cm>`,
  `FLOOR-FINISH-<code>-<cm>`, …); otherwise it turns red and its tooltip says why.
- The navigation shows the result, for example *2 mapped · 1 ignored*.
- The choices are kept until Revit is closed. **Save to File...** writes them to a text file
  (`Layer;ReadAs` per line, `-` for an ignored layer) and **Load from File...** reads it back, for
  another project on the same layer names. A file chosen as the *User Layer Map* in the Default
  Settings is read for every import.
- When a drawing has nothing on Plan2BIM layers, the import says so, lists its layers and still
  opens the settings so you can choose.
- To correct the drawing instead, change it in AutoCAD, save it and click **Reload link** (**Reload
  drawing** for a file on disk): a link is reloaded in Revit, the drawing is read again and the
  settings open again on the Layers page, with your choices kept.

The summary lists the layers read as Plan2BIM layers (*Layer → Plan2BIM layer (elements)*) and,
in red, the layers with elements that were not read.

### Importing an updated drawing

When doors, windows or other elements are added to a drawing that was already imported, import
the whole drawing again with **Skip elements that already exist in the model** checked: only the new
elements are created, and the summary lists how many were already in the model.

| Element | Counts as already in the model when… |
|---------|--------------------------------------|
| Wall | a wall of the same thickness on the same level covers its centreline (within 10 mm) |
| Column | a column on the same level stands at the same place (within 10 mm) |
| Slab, floor finish | a structural (slab) or non-structural (finish) floor on the same level has the same centre (within 10 mm) and area (within 2 %) |
| Door, window, empty opening | an element of the same kind on the same level stands at the same place (within 10 mm) |

- New doors and windows are placed in the walls that are already in the model, so they can be
  imported without importing the walls again. Uncheck *Walls* to import only doors and windows.
- A wall that was lengthened, moved or changed in thickness in the drawing does not match: it is
  created again and Revit reports it as overlapping the old one. Delete the old wall, or undo and
  correct the drawing.
- Elements deleted from the drawing are not deleted from the model.
- Without the option, every chosen element is created again; Revit then reports the overlaps.

### Rooms left behind

Revit does not delete a room with the walls around it, nor when the room is deleted in a view:
the view only loses the room's placement. The room stays in the project as **Not Placed** (or
**Not Enclosed** when its walls are gone), keeps its number and still counts in room schedules.
The import leaves such rooms alone, so their numbers stay taken and the rooms it places get the
next free ones (109 after an earlier 101–108).

To remove them, which only you decide:

1. **View → Schedules → Schedule/Quantities**, category **Rooms**, with the fields *Number*,
   *Name* and *Area*.
2. The rooms left behind show **Not Placed** or **Not Enclosed** in the *Area* column.
3. Select those rows and press **Delete** (or *Rows → Delete* on the ribbon); confirm Revit's
   question.

Rooms whose walls were deleted can also be selected from Revit's warning *Room is not in a
properly enclosed region* and deleted there. *Purge Unused* does not remove rooms. To try an
import again, undo it (**Ctrl+Z**): the whole import, rooms and their numbers included, is one
undo step and leaves nothing behind.

### Door and window types

The *Door and Window Types* table on the *Openings* page lists every door and
window `TYPE` code found in the drawing, with how many blocks use it and their sizes. For each row:

- **Right-click** (or double-click) the *Revit Type* cell and choose a type from the loaded
  families. Types that are not loaded in the project are shown in red.
- Only the codes of the categories chosen for import are listed: windows that are not imported
  need no type.
- Rows cannot be added; deleting a row only clears its type.
- *not mapped* (red) means the code has no type: those doors or windows are not created. The
  error list shows this as a warning; the import is still possible.
- Blocks without a `TYPE` attribute appear as one *(no TYPE)* row per category. Its type is also
  the default for codes without their own type, shown as *(default: …)* in grey.
- Under the table, **Default door type** and **Default window type** set the type of every code
  without a type of its own (the `*` row of the map); they follow the *(no TYPE)* row and the other
  way round. With a default, no code is left unmapped.
- When the size in the drawing differs from the chosen type, a type of the same family with that
  size is used, or the chosen type is duplicated and resized
  (`<Family> - <width>x<height>mm`).

### Saving and loading the type map

**Save to File...** writes the current assignments to a text file, **Load from File...** reads
them back, so the same assignments can be reused in other projects. The easiest way to make a
file is to choose the types once in the table and save them. A file chosen under **Standard Door
and Window Types** in the Default Settings is read for every import.

The file format, one assignment per line:

```
# Plan2BIM opening type map
Category;Code;RevitType
Door;1;M_Single-Flush::0915 x 2134mm
Door;2;M_Double-Flush::1830 x 2134mm
Window;1;M_Fixed::0915 x 1220mm
Window;3;M_Sliding::1300 x 1500mm
Door;*;M_Single-Flush::0915 x 2134mm
```

| Field | Content |
|-------|---------|
| `Category` | `Door` or `Window` (upper or lower case) |
| `Code` | The `TYPE` value of the block; `*` = blocks without `TYPE` and codes without their own line |
| `RevitType` | `Family::Type` as shown in Revit; `Type` alone takes the first type with that name |

- Fields are separated by a semicolon or a tab, so columns copied from Excel also work.
- Empty lines, lines starting with `#` and the `Category;Code;RevitType` header are skipped.
- Save the file as UTF-8 (`.txt` or `.csv`).
- Lines that cannot be read are listed with their line number and reason; the other lines are
  loaded.
- Codes in the file that are not in the current drawing are not listed but are kept for other
  drawings.

## 3. The import summary

After the import a summary window shows what was created and what needs attention. The
elements are already in the model, so you can look at them behind the window: **Keep** finishes
the import, **Back** undoes it completely and returns to the settings. Warnings and
errors (sections that are not imported, failures, warnings of the modules and of Revit) are in
**red**; plain information is in black. **Copy** puts the whole report on the clipboard.

| Section | Meaning | What to do |
|---------|---------|------------|
| Walls / Floors / Columns / Openings created | Created count / requested count | |
| Already in the model, not created again | Elements skipped because they already exist | Nothing; uncheck the option to create them anyway |
| **Elements overlap existing elements** (title) and *Overlaps* | Revit found walls on top of walls or identical elements in the same place, usually because the drawing was imported twice | **Back** removes the whole import; after **Keep**, Undo (**Ctrl+Z**) does |
| Layers read through the layer map | Layers of the drawing read as Plan2BIM layers, as chosen on the Layers page | Nothing; check that each layer went where you meant |
| Layers with drawing not read | Layers whose drawing no reader and no rule uses (notes, furniture, or a layer ignored on the Layers page) | Map it on the Layers page if it should be imported |
| Ambiguous face pairs skipped | A wall face could pair with two lines | Clean up the lines around the given coordinates |
| Walls / Floors / Columns / Openings failed | Elements Revit could not create, with the reason | Check the type, level or geometry named in the message |
| Column notes, Opening notes | Created, but differently (for example a round solid instead of a family, a family that cannot flip) | Usually nothing |
| Opening markers not imported | Blocks that broke a rule (no wall, outside the wall, overlapping) | Fix the block at the given drawing coordinates |
| Opening warnings | Missing attributes, depth mismatch, missing or unclear hinge circle, unmarked gaps in walls | Fix if the default or the orientation is not what you want |
| Other Revit warnings | Any other warning Revit gave while creating the elements | Read the text |

The whole import is **one undo step**: if the result is not what you expected, click **Back**
in the summary (or press Ctrl+Z once after **Keep**), correct the drawing and import again.

## 4. Checklist

- The plan is in model space; its units are found from the walls, or chosen on the General page.
- Wall faces are `LINE`s on `WALL-<cm>` layers, parallel and exactly the thickness apart.
- Columns are closed polylines or circles on `COLUMN` layers.
- Floors are closed polylines or circles on `FLOOR-STRUCTURAL-<cm>` and
  `FLOOR-FINISH-<code>-<cm>` layers, and no finish is thicker than the storey build-up.
- Every door, window and opening has a `door`, `window` or `opening` block in its wall,
  stretched from jamb to jamb.
- Doors and windows have one visible hinge circle, on the opening side, at the hinge end.
- Every door and window block has a `TYPE`; `HEIGHT` and `SILL_HEIGHT` are set where the
  defaults do not apply.
- In Revit, the levels exist and the door and window families are loaded.
- Every code has a Revit type in the *Door and Window Types* table.
- The error list of the import settings shows no errors.
