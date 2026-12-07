#if REVIT_API_AVAILABLE
using Autodesk.Revit.DB;
using Plan2BIM.Core.Walls;
using Plan2BIM.Revit.Common;
using Plan2BIM.Revit.Floors;

namespace Plan2BIM.Revit.Walls;

/// <summary>
/// Creates a Basic Wall on the base level, with the unconnected height or bound to the top level
/// (ending under the slab above: attached to it when the model has it, else by the Top Offset),
/// in its own (sub-)transaction.
/// </summary>
internal sealed class RevitWallWriter
{
    private readonly Document _document;
    private readonly RevitElementCreatePlanner _planner;
    private readonly RevitLevelResolver _levels;
    private readonly RevitWallTypeResolver _types;
    private readonly Dictionary<ElementId, IReadOnlyList<Floor>> _slabsByLevel = new();

    /// <summary>Creates the writer.</summary>
    /// <param name="document">Project document.</param>
    /// <param name="planner">Converts requests to create arguments in feet.</param>
    /// <param name="levels">Shared level resolver.</param>
    /// <param name="types">Wall type resolver.</param>
    public RevitWallWriter(
        Document document, RevitElementCreatePlanner planner, RevitLevelResolver levels, RevitWallTypeResolver types)
    {
        _document = document;
        _planner = planner;
        _levels = levels;
        _types = types;
    }

    /// <summary>Creates the wall of a request.</summary>
    /// <param name="request">Wall request.</param>
    public WallCreationResult Create(WallCreationRequest request)
    {
        WallCreateArgs args;
        try { args = _planner.PlanWall(request); }
        catch (ArgumentException ex) { return WallCreationResult.Fail(request.Id, ex.Message); }

        try
        {
            // A curved wall runs along its centre line arc, through the point half way along it.
            var start = new XYZ(args.StartXFeet, args.StartYFeet, 0);
            var end = new XYZ(args.EndXFeet, args.EndYFeet, 0);
            Curve line = args.ArcMidFeet is (double midX, double midY)
                ? Arc.Create(start, end, new XYZ(midX, midY, 0))
                : Line.CreateBound(start, end);

            if (!_levels.TryResolve(args.LevelName, args.TopLevelName, out Level level, out Level? topLevel, out string? levelError))
                return WallCreationResult.Fail(request.Id, levelError!);

            WallType? wallType = _types.Resolve(args.WallTypeKey, args.ThicknessMm, out string? typeError);
            if (wallType is null)
                return WallCreationResult.Fail(request.Id, typeError ?? "WallType not resolved.");

            using var tx = RevitChangeScope.Start(_document, "Plan2BIM Create Wall");

            Wall wall = Wall.Create(
                _document, line, wallType.Id, level.Id,
                args.HeightFeet, args.BaseOffsetFeet, false, args.IsStructural);

            // An end at the face of a wall that turns into a curved one stays apart: a join there
            // would reach into the join of the straight and the curved wall, and Revit reports the
            // walls as overlapping.
            if (args.UnjoinedStart)
                WallUtils.DisallowWallJoinAtEnd(wall, 0);
            if (args.UnjoinedEnd)
                WallUtils.DisallowWallJoinAtEnd(wall, 1);

            if (topLevel is not null)
            {
                Parameter? topConstraint = wall.get_Parameter(BuiltInParameter.WALL_HEIGHT_TYPE);
                if (topConstraint is null || topConstraint.IsReadOnly)
                    throw new InvalidOperationException("Wall Top Constraint parameter is unavailable or read-only.");

                if (!topConstraint.Set(topLevel.Id))
                    throw new InvalidOperationException("Could not set wall Top Constraint.");

                if (Math.Abs(args.TopOffsetFeet) > 1e-9)
                {
                    Parameter? topOffset = wall.get_Parameter(BuiltInParameter.WALL_TOP_OFFSET);
                    if (topOffset is null || topOffset.IsReadOnly || !topOffset.Set(args.TopOffsetFeet))
                        throw new InvalidOperationException("Could not set wall Top Offset.");
                }

                AttachToSlabAbove(wall, line, topLevel);
            }

            tx.Commit();
            return WallCreationResult.Ok(request.Id, wall.Id.Value.ToString());
        }
        catch (Exception ex)
        {
            // An uncommitted transaction is rolled back when it is disposed.
            return WallCreationResult.Fail(request.Id, ex.Message);
        }
    }

    /// <summary>
    /// Attaches the top of a wall to the slab of its top level that lies over the middle of the wall
    /// (Revit's Attach Top), so the wall follows that slab. Without such a slab, or when Revit
    /// refuses the attachment, the wall keeps its Top Offset.
    /// </summary>
    private void AttachToSlabAbove(Wall wall, Curve line, Level topLevel)
    {
        XYZ middle = line.Evaluate(0.5, true);
        Floor? slab = SlabsBelow(topLevel)
            .Where(f => Covers(f, middle))
            .OrderBy(f => Area(f))
            .FirstOrDefault();
        if (slab is null || !Wall.IsValidTargetAttachment(_document, slab.Id))
            return;

        try
        {
            wall.AddAttachment(slab.Id, AttachmentLocation.Top);
        }
        catch (Autodesk.Revit.Exceptions.ApplicationException)
        {
            // The Top Offset stays in effect.
        }
    }

    /// <summary>Floors of a level that reach below it (slabs, not finishes laid above it), cached per level.</summary>
    private IReadOnlyList<Floor> SlabsBelow(Level level)
    {
        if (_slabsByLevel.TryGetValue(level.Id, out IReadOnlyList<Floor>? cached))
            return cached;

        List<Floor> slabs = new FilteredElementCollector(_document)
            .OfClass(typeof(Floor))
            .Cast<Floor>()
            .Where(f => f.LevelId == level.Id && RevitFloorDepth.BelowLevelFeet(f) > 1e-6)
            .ToList();
        _slabsByLevel[level.Id] = slabs;
        return slabs;
    }

    /// <summary>Whether the plan of a floor's bounding box covers a point (enough to pick the slab over a wall).</summary>
    private static bool Covers(Floor floor, XYZ point)
    {
        BoundingBoxXYZ? box = floor.get_BoundingBox(null);
        return box is not null &&
               point.X >= box.Min.X && point.X <= box.Max.X &&
               point.Y >= box.Min.Y && point.Y <= box.Max.Y;
    }

    /// <summary>Plan area of a floor's bounding box, to prefer the smallest slab around a point.</summary>
    private static double Area(Floor floor)
    {
        BoundingBoxXYZ? box = floor.get_BoundingBox(null);
        return box is null ? double.MaxValue : (box.Max.X - box.Min.X) * (box.Max.Y - box.Min.Y);
    }
}
#endif
