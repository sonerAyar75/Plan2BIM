using DxfToRevit.Core.Import;

namespace DxfToRevit.Core.Floors;

/// <summary>
/// Turns the slabs and finishes that passed the checks into creation requests: the slab top at
/// the level, the finish top at level + build-up (the finished floor) plus the level offset of its level mark, and the type of each floor (slab thickness, or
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
            requests.Add(new FloorCreationRequest(
                slab.Id, FloorLayerKind.Slab, slab.Boundary,
                FloorTypeProperties.Slab(_options.SlabTypeKey, slab.ThicknessMm),
                _session.BaseLevelName, _buildUp.SlabTopOffsetMm, slab.SourceLayer, slab.Handle));
        }

        requests.AddRange(interpretation.Finishes.Where(p => !p.Finish.IsZone).Select(p => Finish(p, null)));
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

    /// <summary>Request id of the finish of a room.</summary>
    /// <param name="roomId">Host identifier of the room.</param>
    public static string RoomFinishId(string roomId) => $"RF-{roomId}";
}
