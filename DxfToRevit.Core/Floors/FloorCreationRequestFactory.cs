using DxfToRevit.Core.Import;

namespace DxfToRevit.Core.Floors;

/// <summary>
/// Turns the slabs and finishes that passed the checks into creation requests: the slab top at
/// the level (a slab step below or above it by its drop), the finish top at level + build-up (the
/// finished floor) plus the level offset of its level mark, and the type of each floor (slab thickness, or
/// finish and screed with the template type of its code).
/// </summary>
public sealed class FloorCreationRequestFactory
{
    private readonly ImportSessionOptions _session;
    private readonly FloorImportOptions _options;
    private readonly FloorBuildUpCalculator _buildUp;

    /// <summary>Creates the factory.</summary>
    /// <param name="session">Session options; floors are placed on <see cref="ImportSessionOptions.BaseLevelName"/>.</param>
    /// <param name="options">Floor options.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public FloorCreationRequestFactory(ImportSessionOptions session, FloorImportOptions options)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _buildUp = new FloorBuildUpCalculator(options.BuildUpDepthMm, options.MinScreedMm);
    }

    /// <summary>The requests of an interpretation: slabs first, then drawn finishes (zones are made with <see cref="FromZones"/>).</summary>
    /// <param name="interpretation">Checked slabs and finishes.</param>
    /// <exception cref="ArgumentNullException"><paramref name="interpretation"/> is <c>null</c>.</exception>
    public IReadOnlyList<FloorCreationRequest> FromInterpretation(FloorInterpretation interpretation)
    {
        ArgumentNullException.ThrowIfNull(interpretation);

        var requests = new List<FloorCreationRequest>();
        foreach (SlabModel slab in interpretation.Slabs)
        {
            // The slab under a ramp slopes with it: its top at the low end lies the build-up below the finish.
            FloorRampPlan? ramp = interpretation.Ramps.FirstOrDefault(r => ReferenceEquals(r.Body, slab));
            requests.Add(new FloorCreationRequest(
                slab.Id, FloorLayerKind.Slab, slab.Boundary,
                FloorTypeProperties.Slab(_options.SlabTypeKey, slab.ThicknessMm),
                _session.BaseLevelName,
                _buildUp.SlabTopOffsetMm + (ramp?.LowOffsetMm ?? slab.TopOffsetMm), slab.SourceLayer, slab.Handle)
            {
                Slope = ramp is null ? null : new FloorSlopeArrow(ramp.Low, ramp.High, ramp.Ratio)
            });
        }

        requests.AddRange(interpretation.Finishes.Where(p => !p.Finish.IsZone).Select(p => Finish(p, p.Finish.Name)));
        return requests;
    }

    /// <summary>
    /// The finish requests of zones, once the rooms are known: each with the comment of the room it
    /// lies in (see <see cref="FloorCreationRequest.Comment"/>).
    /// </summary>
    /// <param name="zones">Zones and their comments.</param>
    /// <exception cref="ArgumentNullException"><paramref name="zones"/> is <c>null</c>.</exception>
    public IReadOnlyList<FloorCreationRequest> FromZones(IEnumerable<(FloorFinishPlan Zone, string? Comment)> zones)
    {
        ArgumentNullException.ThrowIfNull(zones);
        return zones.Select(z => Finish(z.Zone, z.Comment)).ToList();
    }

    /// <summary>The request of a drawn finish or a zone.</summary>
    private FloorCreationRequest Finish(FloorFinishPlan plan, string? comment)
    {
        FloorFinishModel finish = plan.Finish;
        return new FloorCreationRequest(
            finish.Id, FloorLayerKind.Finish, finish.Boundary,
            FloorTypeProperties.Finish(_options.FinishTypeMap.Resolve(finish.Code), finish.Code, plan.BuildUp),
            _session.BaseLevelName, plan.BuildUp.TopOffsetMm, finish.SourceLayer, finish.Handle)
        {
            Comment = comment
        };
    }

    /// <summary>
    /// The comment of the floors in a room: its number and name, for example <c>103 Bedroom</c>,
    /// and for a zone its name after a dash, <c>103 Bedroom - Border</c>.
    /// </summary>
    /// <param name="number">Room number; may be empty.</param>
    /// <param name="name">Room name; may be empty.</param>
    /// <param name="zone">Zone name, for a zone; may be empty.</param>
    /// <returns>The comment, or <c>null</c> when all parts are empty.</returns>
    public static string? Comment(string? number, string? name, string? zone = null)
    {
        string room = string.Join(' ', new[] { number, name }.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!.Trim()));
        string text = string.Join(" - ", new[] { room, zone?.Trim() }.Where(s => !string.IsNullOrEmpty(s)));
        return text.Length == 0 ? null : text;
    }

    /// <summary>
    /// The finish requests of rooms given a finish by their labels: the room outline at the
    /// finished floor, with the type of the label's code. Ids are <c>RF-&lt;room id&gt;</c>.
    /// </summary>
    /// <param name="assignments">Rooms and their labels (<see cref="RoomFinishMatcher"/>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="assignments"/> is <c>null</c>.</exception>
    public IReadOnlyList<FloorCreationRequest> FromRooms(IEnumerable<RoomFinishAssignment> assignments)
    {
        ArgumentNullException.ThrowIfNull(assignments);
        return assignments.Select(a =>
        {
            RoomFinishLabel label = a.Finish.Label;
            return new FloorCreationRequest(
                RoomFinishId(a.Room.Id), FloorLayerKind.Finish, a.Room.Boundary,
                FloorTypeProperties.Finish(_options.FinishTypeMap.Resolve(label.Code), label.Code, a.Finish.BuildUp),
                _session.BaseLevelName, a.Finish.BuildUp.TopOffsetMm, label.SourceLayer, label.Handle)
            {
                Comment = Comment(a.Room.Number, a.RoomName.Length > 0 ? a.RoomName : a.Room.Name)
            };
        }).ToList();
    }

    /// <summary>
    /// The finish requests of the parts of rooms on slab steps (a platform, a pit): like room
    /// finishes, with the part's own id (<c>RF-&lt;room id&gt;-&lt;step id&gt;</c>) and comment.
    /// </summary>
    /// <param name="parts">Parts as room assignments whose room is the part, with their comments.</param>
    /// <exception cref="ArgumentNullException"><paramref name="parts"/> is <c>null</c>.</exception>
    public IReadOnlyList<FloorCreationRequest> FromRoomParts(IEnumerable<(RoomFinishAssignment Part, string? Comment)> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        return parts.Select(p =>
        {
            RoomFinishLabel label = p.Part.Finish.Label;
            return new FloorCreationRequest(
                RoomFinishId(p.Part.Room.Id), FloorLayerKind.Finish, p.Part.Room.Boundary,
                FloorTypeProperties.Finish(_options.FinishTypeMap.Resolve(label.Code), label.Code, p.Part.Finish.BuildUp),
                _session.BaseLevelName, p.Part.Finish.BuildUp.TopOffsetMm, label.SourceLayer, label.Handle)
            {
                Comment = p.Comment
            };
        }).ToList();
    }

    /// <summary>
    /// The requests of raised floors: the top finish over the top outline (id of the top outline),
    /// with the side cladding along its edges, and a fill body from the slab up to the top's screed
    /// (<c>FL-&lt;top id&gt;</c>) unless the body is a concrete slab step, which is a slab request.
    /// </summary>
    /// <param name="raised">Raised floors with their top build-up, comment and cladding.</param>
    /// <exception cref="ArgumentNullException"><paramref name="raised"/> is <c>null</c>.</exception>
    public IReadOnlyList<FloorCreationRequest> FromRaised(
        IEnumerable<(RaisedFloorPlan Plan, FloorBuildUp TopBuildUp, string? Comment, FloorEdgeCladding? Cladding)> raised)
    {
        ArgumentNullException.ThrowIfNull(raised);
        var requests = new List<FloorCreationRequest>();
        foreach ((RaisedFloorPlan plan, FloorBuildUp buildUp, string? comment, FloorEdgeCladding? cladding) in raised)
        {
            FloorFinishModel top = plan.Top;
            requests.Add(new FloorCreationRequest(
                top.Id, FloorLayerKind.Finish, new FloorBoundary(top.Boundary.Outer),
                FloorTypeProperties.Finish(_options.FinishTypeMap.Resolve(top.Code), top.Code, buildUp),
                _session.BaseLevelName, buildUp.TopOffsetMm, top.SourceLayer, top.Handle)
            {
                Comment = comment,
                EdgeCladding = cladding
            });

            if (plan.FillCode is not null && buildUp.SlabOffsetMm > 0)
            {
                requests.Add(new FloorCreationRequest(
                    $"FL-{top.Id}", FloorLayerKind.Finish, new FloorBoundary(plan.BodyOutline),
                    FloorTypeProperties.Fill(_options.SlabTypeKey, plan.FillCode, buildUp.SlabOffsetMm),
                    _session.BaseLevelName, _buildUp.SlabTopOffsetMm + buildUp.SlabOffsetMm, "fill", plan.FillHandle)
                {
                    Comment = comment
                });
            }
        }

        return requests;
    }

    /// <summary>
    /// The requests of sloped areas (showers): a finish floor over the area's outline, its top at
    /// the edges' level, with a variable screed and the shape falling to the drain. Ids are
    /// <c>SL-&lt;handle of the area's outline&gt;</c>.
    /// </summary>
    /// <param name="slopes">Sloped areas with their finish label, build-up at the edges, fall and comment.</param>
    /// <exception cref="ArgumentNullException"><paramref name="slopes"/> is <c>null</c>.</exception>
    public IReadOnlyList<FloorCreationRequest> FromSlopes(
        IEnumerable<(FloorSlopePlan Plan, RoomFinishLabel Label, FloorBuildUp BuildUp, double FallMm, string? Comment)> slopes)
    {
        ArgumentNullException.ThrowIfNull(slopes);
        return slopes.Select(s =>
        {
            var splitLines = new List<(netDxf.Vector2 From, netDxf.Vector2 To)>(s.Plan.Creases);
            IReadOnlyList<netDxf.Vector2> low = s.Plan.DrainPoints;
            if (low.Count > 1)
                splitLines.AddRange(low.Select((p, i) => (p, low[(i + 1) % low.Count])));

            return new FloorCreationRequest(
                $"SL-{s.Plan.Area.Handle}", FloorLayerKind.Finish, new FloorBoundary(s.Plan.Area.Loop),
                FloorTypeProperties.Finish(_options.FinishTypeMap.Resolve(s.Label.Code), s.Label.Code, s.BuildUp).Sloped(),
                _session.BaseLevelName, s.BuildUp.TopOffsetMm, s.Plan.Area.SourceLayer, s.Plan.Area.Handle)
            {
                Comment = s.Comment,
                Shape = new FloorShape(low, s.FallMm, splitLines)
            };
        }).ToList();
    }

    /// <summary>
    /// The requests of ramps (ids <c>RP-&lt;handle&gt;</c>): the finish over the ramp's outline, and the
    /// fill under it when its body is a fill (<c>RPF-&lt;handle&gt;</c>); a slab body is a slab request
    /// with the same slope (see <see cref="FromInterpretation"/>).
    /// </summary>
    /// <remarks>
    /// On a body the finish keeps its thickness and slopes as a plane (a slope arrow from the low end
    /// to the high end; <paramref name="ramps"/> gives its build-up at the low end). Without a body
    /// the slab stays flat and the screed takes up the rise: the finish's top is shaped as a plane
    /// over a flat bottom (its build-up at the high end). A fill's top slopes over a flat bottom too.
    /// </remarks>
    /// <param name="ramps">Ramps with their finish label, build-up, comment, and whether the screed takes up the rise.</param>
    /// <exception cref="ArgumentNullException"><paramref name="ramps"/> is <c>null</c>.</exception>
    public IReadOnlyList<FloorCreationRequest> FromRamps(
        IEnumerable<(FloorRampPlan Plan, RoomFinishLabel Label, FloorBuildUp BuildUp, string? Comment, bool InScreed)> ramps)
    {
        ArgumentNullException.ThrowIfNull(ramps);
        var requests = new List<FloorCreationRequest>();
        foreach ((FloorRampPlan plan, RoomFinishLabel label, FloorBuildUp buildUp, string? comment, bool inScreed) in ramps)
        {
            FloorLoop loop = plan.Area.Loop;
            FloorTypeProperties finish = FloorTypeProperties.Finish(_options.FinishTypeMap.Resolve(label.Code), label.Code, buildUp);
            List<(netDxf.Vector2 Point, double OffsetMm)> ToHigh() =>
                loop.Vertices.Select(v => (v, plan.OffsetAt(v) - plan.HighOffsetMm)).ToList();

            requests.Add(new FloorCreationRequest(
                $"RP-{plan.Area.Handle}", FloorLayerKind.Finish, new FloorBoundary(loop),
                inScreed ? finish.Sloped() : finish,
                _session.BaseLevelName, buildUp.TopOffsetMm, plan.Area.SourceLayer, plan.Area.Handle)
            {
                Comment = comment,
                Slope = inScreed ? null : new FloorSlopeArrow(plan.Low, plan.High, plan.Ratio),
                Shape = inScreed ? new FloorShape(Array.Empty<netDxf.Vector2>(), 0, Array.Empty<(netDxf.Vector2, netDxf.Vector2)>(), ToHigh()) : null
            });

            if (plan.Body is null && plan.Fill is FloorFillOutline fill)
            {
                requests.Add(new FloorCreationRequest(
                    $"RPF-{plan.Area.Handle}", FloorLayerKind.Finish, new FloorBoundary(fill.Loop),
                    FloorTypeProperties.Fill(_options.SlabTypeKey, fill.Code, plan.HighOffsetMm).Sloped(),
                    _session.BaseLevelName, _buildUp.SlabTopOffsetMm + plan.HighOffsetMm, "fill", fill.Handle)
                {
                    Comment = comment,
                    Shape = new FloorShape(Array.Empty<netDxf.Vector2>(), 0, Array.Empty<(netDxf.Vector2, netDxf.Vector2)>(),
                        fill.Loop.Vertices.Select(v => (v, plan.OffsetAt(v) - plan.HighOffsetMm)).ToList())
                });
            }
        }

        return requests;
    }

    /// <summary>
    /// The threshold requests of doorways: the doorway at the finished floor, with a threshold
    /// type of the finish's code (<see cref="FloorTypeProperties.Threshold"/>). Ids are
    /// <c>TH-&lt;opening id&gt;</c>.
    /// </summary>
    /// <param name="thresholds">Doorways with their finish code and build-up.</param>
    /// <exception cref="ArgumentNullException"><paramref name="thresholds"/> is <c>null</c>.</exception>
    public IReadOnlyList<FloorCreationRequest> FromThresholds(
        IEnumerable<(ThresholdModel Doorway, string Code, FloorBuildUp BuildUp)> thresholds)
    {
        ArgumentNullException.ThrowIfNull(thresholds);
        return thresholds.Select(t => new FloorCreationRequest(
            $"TH-{t.Doorway.OpeningId}", FloorLayerKind.Finish, t.Doorway.Boundary,
            FloorTypeProperties.Threshold(_options.FinishTypeMap.Resolve(t.Code), t.Code, t.BuildUp),
            _session.BaseLevelName, t.BuildUp.TopOffsetMm, "threshold", t.Doorway.Handle)).ToList();
    }

    /// <summary>The template floor type key of a finish code (the finish type map), for the material of a side cladding.</summary>
    /// <param name="code">Finish code.</param>
    public string? FinishTypeKey(string code) => _options.FinishTypeMap.Resolve(code);

    /// <summary>Request id of the finish of a room.</summary>
    /// <param name="roomId">Host identifier of the room.</param>
    public static string RoomFinishId(string roomId) => $"RF-{roomId}";
}
