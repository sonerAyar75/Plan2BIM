#if REVIT_API_AVAILABLE
using Autodesk.Revit.DB;
using DxfToRevit.Core.Floors;
using DxfToRevit.Revit.Common;

namespace DxfToRevit.Revit.Floors;

/// <summary>
/// Creates the floor of a request: the outline and its holes as curve loops (arcs kept), the type
/// of <see cref="RevitFloorTypeResolver"/>, on its level with the top at the requested offset.
/// Slabs are structural floors, finishes are not. A floor with an edge cladding (the top of a
/// raised floor) gets a slab edge along its outer top edges (<see cref="RevitSlabEdgeCladding"/>); a
/// sloped floor (a shower) is shaped: its drain points lower, creased to the corners; a ramp slopes
/// along its slope arrow, or has its outline's points moved when its screed takes up the rise.
/// </summary>
internal sealed class RevitFloorWriter
{
    private readonly Document _document;
    private readonly FloorCreateArgsMapper _mapper;
    private readonly RevitLevelResolver _levels;
    private readonly RevitFloorTypeResolver _types;
    private readonly RevitSlabEdgeCladding _cladding;

    /// <summary>Creates the writer.</summary>
    /// <param name="document">Project document.</param>
    /// <param name="mapper">Converts requests to arguments in feet.</param>
    /// <param name="levels">Shared level resolver.</param>
    /// <param name="types">Floor type resolver.</param>
    public RevitFloorWriter(Document document, FloorCreateArgsMapper mapper, RevitLevelResolver levels, RevitFloorTypeResolver types)
    {
        _document = document;
        _mapper = mapper;
        _levels = levels;
        _types = types;
        _cladding = new RevitSlabEdgeCladding(document);
    }

    /// <summary>Creates the floor of a request.</summary>
    /// <param name="request">Floor request.</param>
    public FloorCreationResult Create(FloorCreationRequest request)
    {
        FloorCreateArgs args;
        try { args = _mapper.Map(request); }
        catch (ArgumentException ex) { return FloorCreationResult.Fail(request.Id, ex.Message); }

        try
        {
            Level? level = _levels.Resolve(args.LevelName, out string? levelError);
            if (level is null)
                return FloorCreationResult.Fail(request.Id, levelError ?? "Level not resolved.");

            FloorType? type = _types.Resolve(args, out string? typeError);
            if (type is null)
                return FloorCreationResult.Fail(request.Id, typeError ?? "Floor type not resolved.");

            // The side cladding's type loads a profile family, so it is made before the floor.
            string? claddingNote = null;
            SlabEdgeType? claddingType = null;
            if (args.Cladding is FloorEdgeCladdingArgs cladding)
            {
                claddingType = _cladding.Resolve(cladding, out string? claddingError);
                if (claddingType is null)
                    claddingNote = claddingError ?? "Side cladding not made.";
            }

            var loops = new List<CurveLoop> { Loop(args.Outer, level.Elevation) };
            loops.AddRange(args.Holes.Select(h => Loop(h, level.Elevation)));

            using var tx = RevitChangeScope.Start(_document, "DxfToRevit Create Floor");

            // A ramp slopes as a plane along its arrow; the floor's offset is its height at the tail.
            Line? arrow = args.Slope is FloorSlopeArrowArgs a
                ? Line.CreateBound(new XYZ(a.TailX, a.TailY, level.Elevation), new XYZ(a.HeadX, a.HeadY, level.Elevation))
                : null;
            Floor floor = Floor.Create(_document, loops, type.Id, level.Id, args.IsStructural, arrow, args.Slope?.Ratio ?? 0.0);
            Parameter? offset = floor.get_Parameter(BuiltInParameter.FLOOR_HEIGHTABOVELEVEL_PARAM);
            if (offset is null || offset.IsReadOnly || !offset.Set(args.TopOffsetFeet))
                throw new InvalidOperationException("Could not set the height offset of the floor.");

            // The room the floor belongs to, so that takeoffs can be grouped by room.
            string? note = null;
            if (!string.IsNullOrWhiteSpace(args.Comment))
            {
                Parameter? comments = floor.get_Parameter(BuiltInParameter.ALL_MODEL_INSTANCE_COMMENTS);
                if (comments is null || comments.IsReadOnly || !comments.Set(args.Comment))
                    note = "Comments could not be set.";
            }

            if (args.Shape is FloorShapeArgs shape && ShapeFloor(floor, shape, level.Elevation + args.TopOffsetFeet) is string shapeNote)
                note = note is null ? shapeNote : $"{note} {shapeNote}";

            if (claddingType is not null)
                claddingNote = _cladding.Add(floor, claddingType);
            if (claddingNote is not null)
                note = note is null ? claddingNote : $"{note} {claddingNote}";

            tx.Commit();
            return new FloorCreationResult(request.Id, true, floor.Id.Value.ToString(), note);
        }
        catch (Exception ex)
        {
            // An uncommitted change is rolled back when it is disposed.
            return FloorCreationResult.Fail(request.Id, ex.Message);
        }
    }

    /// <summary>
    /// Shapes a sloped floor: adds the drain's points lower by the fall and the creases between the
    /// outline's corners and them. Call it inside the floor's change scope, after the floor is made.
    /// </summary>
    /// <returns>Why the shape could not be made; <c>null</c> when it was.</returns>
    private string? ShapeFloor(Floor floor, FloorShapeArgs shape, double elevationFeet)
    {
        try
        {
            _document.Regenerate();
            SlabShapeEditor editor = floor.GetSlabShapeEditor();
            if (!editor.IsEnabled)
                editor.Enable();

            // A top sloping over a flat bottom: the outline's points move off the top.
            foreach (((double X, double Y) point, double offset) in shape.EdgeOffsets ?? Array.Empty<((double X, double Y), double)>())
            {
                SlabShapeVertex? corner = editor.SlabShapeVertices.Cast<SlabShapeVertex>()
                    .FirstOrDefault(v => Math.Abs(v.Position.X - point.X) < 0.01 && Math.Abs(v.Position.Y - point.Y) < 0.01);
                if (corner is not null)
                    editor.ModifySubElement(corner, offset);
            }

            if (shape.LowPoints.Count == 0)
                return null;

            IList<SlabShapeVertex> low = editor.AddPoints(shape.LowPoints.Select(p => new XYZ(p.X, p.Y, elevationFeet)).ToList());
            foreach (SlabShapeVertex vertex in low)
                editor.ModifySubElement(vertex, -shape.FallFeet);

            SlabShapeVertex? Nearest((double X, double Y) p) =>
                editor.SlabShapeVertices.Cast<SlabShapeVertex>()
                    .OrderBy(v => Math.Pow(v.Position.X - p.X, 2) + Math.Pow(v.Position.Y - p.Y, 2))
                    .FirstOrDefault(v => Math.Abs(v.Position.X - p.X) < 0.01 && Math.Abs(v.Position.Y - p.Y) < 0.01);

            int missing = 0;
            foreach (((double X, double Y) from, (double X, double Y) to) in shape.SplitLines)
            {
                SlabShapeVertex? a = Nearest(from), b = Nearest(to);
                if (a is null || b is null)
                {
                    missing++;
                    continue;
                }

                editor.AddSplitLine(a, b);
            }

            return missing == 0 ? null : $"Slope: {missing} crease(s) could not be drawn; check the shape in Revit.";
        }
        catch (Exception ex)
        {
            return $"Slope not made: {ex.Message}";
        }
    }

    /// <summary>A closed curve loop of lines and arcs at the elevation.</summary>
    private static CurveLoop Loop(IReadOnlyList<FloorCurveArgs> edges, double elevationFeet)
    {
        var loop = new CurveLoop();
        foreach (FloorCurveArgs edge in edges)
        {
            var start = new XYZ(edge.StartXFeet, edge.StartYFeet, elevationFeet);
            var end = new XYZ(edge.EndXFeet, edge.EndYFeet, elevationFeet);
            Curve curve = edge.IsArc
                ? Arc.Create(start, end, new XYZ(edge.MidXFeet!.Value, edge.MidYFeet!.Value, elevationFeet))
                : Line.CreateBound(start, end);
            loop.Append(curve);
        }

        return loop;
    }
}
#endif
