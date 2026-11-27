using DxfToRevit.Core.Floors;

namespace DxfToRevit.Core.InMemory;

/// <summary>
/// In-memory <see cref="IRoomHost"/> with given rooms: it records the separation lines and the
/// room descriptions, so the room finish flow is tested without Revit.
/// </summary>
public sealed class InMemoryRoomHost : IRoomHost
{
    private readonly IReadOnlyList<RoomOutline> _rooms;
    private readonly Dictionary<string, RoomDescription> _descriptions = new(StringComparer.Ordinal);
    private readonly List<RoomSeparationLine> _separations = new();

    /// <summary>Creates the host.</summary>
    /// <param name="rooms">The rooms of the level, as the host would find them.</param>
    /// <exception cref="ArgumentNullException"><paramref name="rooms"/> is <c>null</c>.</exception>
    public InMemoryRoomHost(IReadOnlyList<RoomOutline> rooms)
    {
        _rooms = rooms ?? throw new ArgumentNullException(nameof(rooms));
    }

    /// <summary>Room descriptions written, by room id.</summary>
    public IReadOnlyDictionary<string, RoomDescription> Descriptions => _descriptions;

    /// <summary>Separation lines received.</summary>
    public IReadOnlyList<RoomSeparationLine> Separations => _separations;

    /// <summary>Level the rooms were placed on, <c>null</c> before <see cref="PlaceRooms"/>.</summary>
    public string? LevelName { get; private set; }

    /// <inheritdoc />
    public RoomPlacement PlaceRooms(string? levelName, IReadOnlyList<RoomSeparationLine> separations)
    {
        ArgumentNullException.ThrowIfNull(separations);
        LevelName = levelName;
        _separations.AddRange(separations);
        return new RoomPlacement(_rooms, _rooms.Count, separations.Count, Array.Empty<string>());
    }

    /// <inheritdoc />
    public string? DescribeRoom(string roomId, RoomDescription description)
    {
        ArgumentNullException.ThrowIfNull(description);
        if (!_rooms.Any(r => r.Id == roomId))
            return $"Room {roomId} not found.";

        _descriptions[roomId] = description;
        return null;
    }
}
