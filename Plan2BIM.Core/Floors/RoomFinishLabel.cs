using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// A text on a <c>FLOOR-FINISH-&lt;code&gt;-&lt;cm&gt;</c> layer: the room it stands in gets that
/// finish, laid over the whole room, and the text is the name of the room. The room outline comes
/// from the host (Revit rooms bounded by the walls), not from the drawing.
/// </summary>
public sealed class RoomFinishLabel
{
    /// <summary>Creates a label.</summary>
    /// <param name="id">Identifier (for example <c>R001</c>).</param>
    /// <param name="sourceLayer">Source layer name.</param>
    /// <param name="handle">Drawing handle of the text.</param>
    /// <param name="positionMm">Insertion point of the text in the plan, in millimetres.</param>
    /// <param name="code">Finish code (for example <c>CARPET</c>).</param>
    /// <param name="finishThicknessMm">Finish thickness without the screed, in millimetres.</param>
    /// <param name="roomName">Room name: the text, trimmed; empty when the text is empty.</param>
    /// <exception cref="ArgumentException">The id, layer, handle or code is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="finishThicknessMm"/> is not positive.</exception>
    public RoomFinishLabel(
        string id,
        string sourceLayer,
        string handle,
        Vector2 positionMm,
        string code,
        double finishThicknessMm,
        string? roomName)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id cannot be empty.", nameof(id));
        if (string.IsNullOrWhiteSpace(sourceLayer))
            throw new ArgumentException("Source layer cannot be empty.", nameof(sourceLayer));
        if (string.IsNullOrWhiteSpace(handle))
            throw new ArgumentException("Handle cannot be empty.", nameof(handle));
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code cannot be empty.", nameof(code));
        if (!(finishThicknessMm > 0))
            throw new ArgumentOutOfRangeException(nameof(finishThicknessMm));

        Id = id;
        SourceLayer = sourceLayer;
        Handle = handle;
        PositionMm = positionMm;
        Code = code;
        FinishThicknessMm = finishThicknessMm;
        RoomName = roomName?.Trim() ?? string.Empty;
    }

    /// <summary>Identifier.</summary>
    public string Id { get; }

    /// <summary>Source layer name.</summary>
    public string SourceLayer { get; }

    /// <summary>Drawing handle of the text.</summary>
    public string Handle { get; }

    /// <summary>Insertion point of the text in the plan, in millimetres.</summary>
    public Vector2 PositionMm { get; }

    /// <summary>Finish code.</summary>
    public string Code { get; }

    /// <summary>Finish thickness without the screed, in millimetres.</summary>
    public double FinishThicknessMm { get; }

    /// <summary>Room name; empty when the text is empty.</summary>
    public string RoomName { get; }
}
