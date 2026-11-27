#if REVIT_API_AVAILABLE
using Autodesk.Revit.DB;
using DxfToRevit.Core.Floors;
using DxfToRevit.Revit.Common;

namespace DxfToRevit.Revit.Floors;

/// <summary>
/// Creates the floor of a request: the outline and its holes as curve loops (arcs kept), the type
/// of <see cref="RevitFloorTypeResolver"/>, on its level with the top at the requested offset.
/// Slabs are structural floors, finishes are not.
/// </summary>
internal sealed class RevitFloorWriter
{
    private readonly Document _document;
    private readonly FloorCreateArgsMapper _mapper;
    private readonly RevitLevelResolver _levels;
    private readonly RevitFloorTypeResolver _types;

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

            var loops = new List<CurveLoop> { Loop(args.Outer, level.Elevation) };
            loops.AddRange(args.Holes.Select(h => Loop(h, level.Elevation)));

            using var tx = RevitChangeScope.Start(_document, "DxfToRevit Create Floor");

            Floor floor = Floor.Create(_document, loops, type.Id, level.Id, args.IsStructural, null, 0.0);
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

            tx.Commit();
            return new FloorCreationResult(request.Id, true, floor.Id.Value.ToString(), note);
        }
        catch (Exception ex)
        {
            // An uncommitted change is rolled back when it is disposed.
            return FloorCreationResult.Fail(request.Id, ex.Message);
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
