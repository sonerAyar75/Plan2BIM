using Plan2BIM.Core.Import;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// Base of the creators of the floors worked out while creating (room finishes, zones, raised
/// floors, slopes, ramps and thresholds): creates their requests, leaving out those already in the model.
/// </summary>
internal abstract class FloorPartCreator
{
    /// <summary>Creates the creator.</summary>
    /// <param name="service">Validates the requests and calls the host creators.</param>
    protected FloorPartCreator(BuildingModelService service)
    {
        Service = service;
    }

    /// <summary>Validates the requests and calls the host creators.</summary>
    protected BuildingModelService Service { get; }

    /// <summary>
    /// Creates the requests that are not in the model yet (when the existing elements are skipped)
    /// and adds the results; returns how many were already in the model.
    /// </summary>
    protected int CreateNew(RoomFinishWork work, IReadOnlyList<FloorCreationRequest> requests, List<FloorCreationResult> results)
    {
        int existing = 0;
        if (work.Existing is not null)
        {
            ExistingSplit<FloorCreationRequest> split = ExistingElementMatcher.Split(requests, r => r.Id, work.Existing.FindFloor);
            existing = split.Existing.Count;
            requests = split.New;
        }

        results.AddRange(Service.CreateFloors(requests));
        return existing;
    }

    /// <summary>The smallest of the rooms whose outline encloses <paramref name="outline"/>, or <c>null</c>.</summary>
    protected static RoomOutline? RoomAround(IEnumerable<RoomOutline>? rooms, FloorLoop outline) =>
        rooms?
            .Where(r => r.Boundary.Outer.Encloses(outline, 1.0))
            .OrderBy(r => r.Boundary.Outer.Area)
            .FirstOrDefault();
}
