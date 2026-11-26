namespace DxfToRevit.Core.Floors;

/// <summary>
/// A room of the host model (in Revit a room bounded by the faces of the walls, columns and room
/// separation lines), given to <see cref="RoomFinishMatcher"/> to find its label.
/// </summary>
/// <param name="Id">Host identifier of the room.</param>
/// <param name="Boundary">Outline of the room, with the columns or shafts inside it as holes.</param>
public sealed record RoomOutline(string Id, FloorBoundary Boundary);
