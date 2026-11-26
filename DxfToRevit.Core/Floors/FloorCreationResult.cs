namespace DxfToRevit.Core.Floors;

/// <summary>Outcome of creating one floor in a host model.</summary>
/// <remarks>A successful result may carry an informational <see cref="Message"/>.</remarks>
public sealed class FloorCreationResult
{
    /// <summary>Creates a result.</summary>
    /// <param name="requestId">Identifier of the originating request.</param>
    /// <param name="success">Whether the floor was created.</param>
    /// <param name="hostElementId">Host element identifier, when created.</param>
    /// <param name="message">Error message or informational note.</param>
    /// <exception cref="ArgumentException"><paramref name="requestId"/> is empty.</exception>
    public FloorCreationResult(string requestId, bool success, string? hostElementId = null, string? message = null)
    {
        if (string.IsNullOrWhiteSpace(requestId))
            throw new ArgumentException("Request id cannot be empty.", nameof(requestId));

        RequestId = requestId;
        Success = success;
        HostElementId = hostElementId;
        Message = message;
    }

    /// <summary>Identifier of the <see cref="FloorCreationRequest"/> this result belongs to.</summary>
    public string RequestId { get; }

    /// <summary><c>true</c> when the host created the floor.</summary>
    public bool Success { get; }

    /// <summary>Host element identifier; <c>null</c> on failure.</summary>
    public string? HostElementId { get; }

    /// <summary>Error message on failure, or an optional note on success.</summary>
    public string? Message { get; }

    /// <summary>Creates a successful result without a note.</summary>
    /// <param name="requestId">Identifier of the originating request.</param>
    /// <param name="hostElementId">Identifier of the created host element.</param>
    public static FloorCreationResult Ok(string requestId, string hostElementId) => new(requestId, true, hostElementId);

    /// <summary>Creates a failed result.</summary>
    /// <param name="requestId">Identifier of the originating request.</param>
    /// <param name="message">Reason for the failure.</param>
    public static FloorCreationResult Fail(string requestId, string message) => new(requestId, false, message: message);
}
