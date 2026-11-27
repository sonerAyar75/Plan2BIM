namespace DxfToRevit.Core.Floors;

/// <summary>What <see cref="RoomFinishMatcher"/> made of the rooms and the labels.</summary>
/// <param name="Assignments">Rooms that get a finish.</param>
/// <param name="Issues">Labels outside the rooms, rooms with conflicting labels, rooms without a finish.</param>
public sealed record class RoomFinishMatch(IReadOnlyList<RoomFinishAssignment> Assignments, IReadOnlyList<FloorIssue> Issues);
