namespace DxfToRevit.Core.Floors;

/// <summary>
/// The rooms of the host model, for room finishes: places the rooms of a level and describes them.
/// In Revit the rooms are bounded by the faces of the walls, the columns and the room separation
/// lines, so the walls must already be in the model.
/// </summary>
public interface IRoomHost
{
    /// <summary>
    /// Draws the separation lines, places a room in every enclosed area of the level that has none
    /// and returns all rooms of the level with their outlines.
    /// </summary>
    /// <param name="levelName">Level of the import; the host default when <c>null</c>.</param>
    /// <param name="separations">Lines that close rooms where there is no wall.</param>
    RoomPlacement PlaceRooms(string? levelName, IReadOnlyList<RoomSeparationLine> separations);

    /// <summary>Gives a room its name and its floor finish.</summary>
    /// <param name="roomId">Host identifier of the room (<see cref="RoomOutline.Id"/>).</param>
    /// <param name="description">What to write.</param>
    /// <returns>A note when something could not be written; <c>null</c> otherwise.</returns>
    string? DescribeRoom(string roomId, RoomDescription description);
}

/// <summary>The rooms of a level after <see cref="IRoomHost.PlaceRooms"/>.</summary>
/// <param name="Rooms">Every enclosed room of the level, with its outline.</param>
/// <param name="CreatedRooms">How many of them were placed now.</param>
/// <param name="CreatedSeparations">How many separation lines were drawn now.</param>
/// <param name="Notes">What could not be done, for the summary.</param>
public sealed record class RoomPlacement(
    IReadOnlyList<RoomOutline> Rooms,
    int CreatedRooms,
    int CreatedSeparations,
    IReadOnlyList<string> Notes);

/// <summary>What a room is given by its label.</summary>
/// <param name="Name">Room name; an empty name keeps the room's own name.</param>
/// <param name="FinishCode">Floor finish code (Revit's <c>Floor Finish</c>).</param>
/// <remarks>
/// The base of the room stays at the level: a base offset above the computation height of the
/// level (often 0) makes Revit refuse the room, which then has no area.
/// </remarks>
public sealed record class RoomDescription(string Name, string FinishCode);
