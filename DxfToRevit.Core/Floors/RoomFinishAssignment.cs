namespace DxfToRevit.Core.Floors;

/// <summary>A room that gets a finish over its whole outline, and its name.</summary>
/// <param name="Room">The room of the host model.</param>
/// <param name="Finish">The label giving the finish, with its build-up.</param>
/// <param name="RoomName">Name for the room: the first non-empty text of its labels, or empty.</param>
public sealed record class RoomFinishAssignment(RoomOutline Room, RoomFinishPlan Finish, string RoomName);
