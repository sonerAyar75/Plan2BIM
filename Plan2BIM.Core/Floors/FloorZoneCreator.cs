using Plan2BIM.Core.Import;

namespace Plan2BIM.Core.Floors;

/// <summary>Creates the floor zones: finishes of their own drawn inside a room.</summary>
internal sealed class FloorZoneCreator : FloorPartCreator
{
    /// <summary>Creates the creator.</summary>
    /// <param name="service">Validates the requests and calls the host creators.</param>
    public FloorZoneCreator(BuildingModelService service)
        : base(service)
    {
    }

    /// <summary>
    /// Creates the zones, each with the comment of the room it lies in (its number, name and the
    /// zone's name); a zone in no single room is created without one and reported.
    /// </summary>
    public void Create(
        RoomFinishWork work, IReadOnlyList<FloorFinishPlan> zones, RoomPlacement? placement,
        IReadOnlyList<RoomFinishAssignment> assigned, List<FloorCreationResult> results, List<ImportReportSection> sections)
    {
        if (zones.Count == 0)
            return;

        var issues = new List<FloorIssue>();
        var planned = new List<(FloorFinishPlan Zone, string? Comment)>();
        foreach (FloorFinishPlan zone in zones)
        {
            string? comment = FloorCreationRequestFactory.Comment(null, null, ZoneLabel(zone.Finish));
            if (placement is not null)
            {
                RoomOutline? room = RoomAround(placement.Rooms, zone.Finish.Boundary.Outer);
                if (room is null)
                {
                    issues.Add(FloorIssue.Warning(
                        FloorIssueCode.ZoneOutsideRoom, zone.Finish.Handle, zone.Finish.Boundary.Outer.Centroid,
                        $"Zone {zone.Finish.Id} ({zone.Finish.SourceLayer}) does not lie inside one room; " +
                        "the room around it is not cut, so the floors may overlap there."));
                }
                else
                {
                    string name = assigned.FirstOrDefault(a => a.Room.Id == room.Id)?.RoomName is { Length: > 0 } n ? n : room.Name;
                    comment = FloorCreationRequestFactory.Comment(room.Number, name, ZoneLabel(zone.Finish));
                }
            }

            planned.Add((zone, comment));
        }

        int existing = CreateNew(work, work.Factory.FromZones(planned), results);
        var lines = new List<string>
        {
            $"Zones with a finish of their own: {zones.Count}" + (existing > 0 ? $" ({existing} already in the model)." : ".")
        };
        lines.AddRange(planned.Select(p =>
            $"{p.Zone.Finish.Id}: {p.Zone.Finish.Code}, {p.Zone.Finish.Boundary.Area / 1e6:0.00} m²" +
            (p.Comment is null ? string.Empty : $" ({p.Comment})")));
        sections.Add(new ImportReportSection("Floor zones", zones.Count, lines, ImportReportSeverity.Info));
        FloorReportSections.AddSection(sections, "Floor zone warnings", issues, ImportReportSeverity.Warning);
    }

    /// <summary>The name of a zone for its comment: its label's text, or its id.</summary>
    private static string ZoneLabel(FloorFinishModel zone) =>
        string.IsNullOrWhiteSpace(zone.ZoneName) ? zone.Id : zone.ZoneName!;
}
