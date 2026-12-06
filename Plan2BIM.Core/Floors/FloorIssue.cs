using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// A problem found with a slab or a floor finish, shown in the import summary.
/// Errors prevent the floor from being created; warnings do not.
/// </summary>
public sealed class FloorIssue
{
    /// <summary>Creates an issue.</summary>
    /// <param name="severity">Severity.</param>
    /// <param name="code">Problem kind.</param>
    /// <param name="handle">Drawing handle of the outline, if any.</param>
    /// <param name="locationMm">Location in millimetres, for finding it in the drawing.</param>
    /// <param name="message">Description.</param>
    /// <exception cref="ArgumentException"><paramref name="message"/> is empty.</exception>
    public FloorIssue(
        FloorIssueSeverity severity,
        FloorIssueCode code,
        string? handle,
        Vector2 locationMm,
        string message)
    {
        if (string.IsNullOrWhiteSpace(message))
            throw new ArgumentException("Message cannot be empty.", nameof(message));

        Severity = severity;
        Code = code;
        Handle = handle;
        LocationMm = locationMm;
        Message = message;
    }

    /// <summary>Severity.</summary>
    public FloorIssueSeverity Severity { get; }

    /// <summary>Problem kind.</summary>
    public FloorIssueCode Code { get; }

    /// <summary>Drawing handle of the outline; <c>null</c> when the issue concerns a layer.</summary>
    public string? Handle { get; }

    /// <summary>Location in millimetres.</summary>
    public Vector2 LocationMm { get; }

    /// <summary>Human-readable description.</summary>
    public string Message { get; }

    /// <summary>Creates an error.</summary>
    /// <param name="code">Problem kind.</param>
    /// <param name="handle">Drawing handle, if any.</param>
    /// <param name="location">Location in millimetres.</param>
    /// <param name="message">Description.</param>
    public static FloorIssue Error(FloorIssueCode code, string? handle, Vector2 location, string message) =>
        new(FloorIssueSeverity.Error, code, handle, location, message);

    /// <summary>Creates a warning.</summary>
    /// <param name="code">Problem kind.</param>
    /// <param name="handle">Drawing handle, if any.</param>
    /// <param name="location">Location in millimetres.</param>
    /// <param name="message">Description.</param>
    public static FloorIssue Warning(FloorIssueCode code, string? handle, Vector2 location, string message) =>
        new(FloorIssueSeverity.Warning, code, handle, location, message);

    /// <inheritdoc />
    public override string ToString() =>
        $"{Severity} {Code} at ({LocationMm.X:0}, {LocationMm.Y:0}): {Message}";
}
