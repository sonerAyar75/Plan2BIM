namespace DxfToRevit.Core.Floors;

/// <summary>
/// A room of the host model (in Revit a room bounded by the faces of the walls, columns and room
/// separation lines), given to <see cref="RoomFinishMatcher"/> to find its label.
/// </summary>
/// <param name="Id">Host identifier of the room.</param>
/// <param name="Boundary">Outline of the room, with the columns or shafts inside it as holes.</param>
/// <param name="Number">Room number as the host shows it; may be empty.</param>
/// <param name="Name">Room name in the host model before the import; may be empty.</param>
public sealed record class RoomOutline(string Id, FloorBoundary Boundary, string Number = "", string Name = "");
