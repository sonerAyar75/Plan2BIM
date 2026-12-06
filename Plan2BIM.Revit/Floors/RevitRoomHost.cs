#if REVIT_API_AVAILABLE
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Architecture;
using Plan2BIM.Core.Floors;
using Plan2BIM.Revit.Common;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Revit.Floors;

/// <summary>
/// <see cref="IRoomHost"/> on a Revit document: draws the room separation lines in a plan view of
/// the level, places a room in every enclosed area of the level without one
/// (<c>NewRooms2</c>), numbers the new rooms by storey (<see cref="StoreyRoomNumbering"/>) and reads the
/// room outlines at the faces of the walls and columns.
/// </summary>
internal sealed class RevitRoomHost : IRoomHost
{
    /// <summary>Distance (feet) within which two separation lines count as the same line.</summary>
    private const double SameLineToleranceFeet = 0.01;

    private readonly Document _document;
    private readonly RevitLevelResolver _levels;

    /// <summary>Creates the host.</summary>
    /// <param name="document">Project document.</param>
    /// <param name="levels">Shared level resolver.</param>
    public RevitRoomHost(Document document, RevitLevelResolver levels)
    {
        _document = document ?? throw new ArgumentNullException(nameof(document));
        _levels = levels ?? throw new ArgumentNullException(nameof(levels));
    }

    /// <inheritdoc />
    public RoomPlacement PlaceRooms(string? levelName, IReadOnlyList<RoomSeparationLine> separations)
    {
        ArgumentNullException.ThrowIfNull(separations);
        var notes = new List<string>();
        Level? level = _levels.Resolve(levelName, out string? error);
        if (level is null)
            return new RoomPlacement(Array.Empty<RoomOutline>(), 0, 0, new[] { error ?? "Level not found." });

        int lines = DrawSeparations(level, separations, notes);

        // The walls and the separation lines bound the rooms only after a regeneration.
        _document.Regenerate();
        int placed = 0;
        try
        {
            using RevitChangeScope scope = RevitChangeScope.Start(_document, "Plan2BIM Place Rooms");
            ICollection<ElementId> created = _document.Create.NewRooms2(level);
            placed = created.Count;
            NumberByStorey(level, created, notes);
            scope.Commit();
        }
        catch (Autodesk.Revit.Exceptions.ApplicationException ex)
        {
            notes.Add($"Rooms could not be placed: {ex.Message}");
        }

        _document.Regenerate();

        var options = new SpatialElementBoundaryOptions { SpatialElementBoundaryLocation = SpatialElementBoundaryLocation.Finish };
        var rooms = new List<RoomOutline>();
        foreach (Room room in new FilteredElementCollector(_document)
                     .OfCategory(BuiltInCategory.OST_Rooms)
                     .WhereElementIsNotElementType()
                     .OfType<Room>()
                     .Where(r => r.LevelId == level.Id && r.Area > 0))
        {
            FloorBoundary? boundary = Outline(room.GetBoundarySegments(options));
            if (boundary is null)
                notes.Add($"Room {room.Number} ({room.Id.Value}): its outline could not be read.");
            else
                rooms.Add(new RoomOutline(room.Id.Value.ToString(), boundary, room.Number ?? string.Empty,
                    room.get_Parameter(BuiltInParameter.ROOM_NAME)?.AsString() ?? string.Empty));
        }

        return new RoomPlacement(rooms, placed, lines, notes);
    }

    /// <summary>
    /// Numbers the rooms just placed by storey (101, 102, ... on the first storey; see
    /// <see cref="StoreyRoomNumbering"/>), skipping the numbers already used in the project.
    /// </summary>
    private void NumberByStorey(Level level, ICollection<ElementId> created, List<string> notes)
    {
        List<Room> rooms = created.Select(id => _document.GetElement(id)).OfType<Room>().ToList();
        if (rooms.Count == 0)
            return;

        _document.Regenerate();
        List<double> elevations = new FilteredElementCollector(_document).OfClass(typeof(Level)).Cast<Level>()
            .Select(l => l.Elevation).ToList();
        string prefix = StoreyRoomNumbering.StoreyPrefix(elevations, level.Elevation);
        var createdIds = new HashSet<ElementId>(created);
        IEnumerable<string> used = new FilteredElementCollector(_document)
            .OfCategory(BuiltInCategory.OST_Rooms).WhereElementIsNotElementType().OfType<Room>()
            .Where(r => !createdIds.Contains(r.Id))
            .Select(r => r.Number ?? string.Empty);
        List<(double X, double Y)> positions = rooms
            .Select(r => r.Location is LocationPoint p
                ? (LengthUnitConverter.FeetToMm(p.Point.X), LengthUnitConverter.FeetToMm(p.Point.Y))
                : (0.0, 0.0))
            .ToList();

        IReadOnlyList<string> numbers = StoreyRoomNumbering.Numbers(prefix, positions, used);
        for (int i = 0; i < rooms.Count; i++)
        {
            if (!Set(rooms[i], BuiltInParameter.ROOM_NUMBER, numbers[i]))
                notes.Add($"Room {rooms[i].Id.Value}: its number {numbers[i]} could not be set.");
        }
    }

    /// <inheritdoc />
    public string? DescribeRoom(string roomId, RoomDescription description)
    {
        ArgumentNullException.ThrowIfNull(description);
        if (!long.TryParse(roomId, out long id) || _document.GetElement(new ElementId(id)) is not Room room)
            return "the room was not found.";

        try
        {
            using RevitChangeScope scope = RevitChangeScope.Start(_document, "Plan2BIM Describe Room");
            var failed = new List<string>();
            if (description.Name.Length > 0 && !Set(room, BuiltInParameter.ROOM_NAME, description.Name))
                failed.Add("name");
            if (!Set(room, BuiltInParameter.ROOM_FINISH_FLOOR, description.FinishCode))
                failed.Add("floor finish");
            scope.Commit();
            return failed.Count == 0 ? null : $"could not set its {string.Join(", ", failed)}.";
        }
        catch (Autodesk.Revit.Exceptions.ApplicationException ex)
        {
            return ex.Message;
        }
    }

    /// <summary>
    /// Draws the separation lines that are not drawn yet in a floor plan view of the level; returns
    /// how many were drawn.
    /// </summary>
    private int DrawSeparations(Level level, IReadOnlyList<RoomSeparationLine> separations, List<string> notes)
    {
        if (separations.Count == 0)
            return 0;

        ViewPlan? view = new FilteredElementCollector(_document)
            .OfClass(typeof(ViewPlan))
            .Cast<ViewPlan>()
            .FirstOrDefault(v => !v.IsTemplate && v.ViewType == ViewType.FloorPlan && v.GenLevel?.Id == level.Id);
        if (view is null)
        {
            notes.Add($"Level {level.Name} has no floor plan view; the {separations.Count} room separation line(s) were not drawn.");
            return 0;
        }

        List<Line> existing = new FilteredElementCollector(_document)
            .OfCategory(BuiltInCategory.OST_RoomSeparationLines)
            .WhereElementIsNotElementType()
            .OfType<CurveElement>()
            .Select(c => c.GeometryCurve)
            .OfType<Line>()
            .ToList();

        var curves = new CurveArray();
        foreach (RoomSeparationLine separation in separations)
        {
            XYZ start = Point(separation.StartMm, level.Elevation);
            XYZ end = Point(separation.EndMm, level.Elevation);
            if (existing.Any(l => SameLine(l, start, end)))
                continue;
            curves.Append(Line.CreateBound(start, end));
        }

        if (curves.Size == 0)
            return 0;

        try
        {
            using RevitChangeScope scope = RevitChangeScope.Start(_document, "Plan2BIM Room Separation Lines");
            SketchPlane plane = SketchPlane.Create(_document, Plane.CreateByNormalAndOrigin(XYZ.BasisZ, new XYZ(0, 0, level.Elevation)));
            int drawn = _document.Create.NewRoomBoundaryLines(plane, curves, view).Size;
            scope.Commit();
            return drawn;
        }
        catch (Autodesk.Revit.Exceptions.ApplicationException ex)
        {
            notes.Add($"Room separation lines could not be drawn: {ex.Message}");
            return 0;
        }
    }

    /// <summary>
    /// The outline of a room from its boundary loops, in millimetres: the largest loop is the outer
    /// one, the others are holes (columns). Arcs keep their bulge, other curves are tessellated.
    /// </summary>
    internal static FloorBoundary? Outline(IList<IList<BoundarySegment>>? loops)
    {
        if (loops is null || loops.Count == 0)
            return null;

        var built = new List<FloorLoop>();
        foreach (IList<BoundarySegment> loop in loops)
        {
            var vertices = new List<Vector2>();
            var bulges = new List<double>();
            foreach (BoundarySegment segment in loop)
            {
                Curve curve = segment.GetCurve();
                if (curve is Arc arc)
                {
                    vertices.Add(Plan(arc.GetEndPoint(0)));
                    double sweep = arc.Length / arc.Radius;
                    bulges.Add(Math.Tan(sweep / 4.0) * (arc.Normal.Z >= 0 ? 1 : -1));
                }
                else if (curve is Line)
                {
                    vertices.Add(Plan(curve.GetEndPoint(0)));
                    bulges.Add(0);
                }
                else
                {
                    IList<XYZ> points = curve.Tessellate();
                    for (int i = 0; i + 1 < points.Count; i++)
                    {
                        vertices.Add(Plan(points[i]));
                        bulges.Add(0);
                    }
                }
            }

            try
            {
                built.Add(new FloorLoop(vertices, bulges));
            }
            catch (ArgumentException)
            {
                // A loop without area (a sliver between two walls) is left out.
            }
        }

        if (built.Count == 0)
            return null;

        FloorLoop outer = built.OrderByDescending(l => l.Area).First();
        return new FloorBoundary(outer, built.Where(l => !ReferenceEquals(l, outer)).ToList());
    }

    /// <summary>A plan point in millimetres.</summary>
    private static Vector2 Plan(XYZ point) =>
        new(LengthUnitConverter.FeetToMm(point.X), LengthUnitConverter.FeetToMm(point.Y));

    /// <summary>A point of the level, in feet.</summary>
    private static XYZ Point(Vector2 mm, double elevation) =>
        new(LengthUnitConverter.MmToFeet(mm.X), LengthUnitConverter.MmToFeet(mm.Y), elevation);

    /// <summary>Whether a line joins the same two plan points (in either direction).</summary>
    private static bool SameLine(Line line, XYZ start, XYZ end)
    {
        XYZ a = line.GetEndPoint(0);
        XYZ b = line.GetEndPoint(1);
        return (Near(a, start) && Near(b, end)) || (Near(a, end) && Near(b, start));
    }

    /// <summary>Whether two points coincide in the plan.</summary>
    private static bool Near(XYZ a, XYZ b) =>
        Math.Abs(a.X - b.X) < SameLineToleranceFeet && Math.Abs(a.Y - b.Y) < SameLineToleranceFeet;

    /// <summary>Sets a parameter; <c>false</c> when the room has no such writable parameter.</summary>
    private static bool Set(Room room, BuiltInParameter id, string value)
    {
        Parameter? parameter = room.get_Parameter(id);
        return parameter is { IsReadOnly: false } && parameter.Set(value);
    }
}
#endif
