namespace DxfToRevit.Core.Floors;

/// <summary>Host-independent contract for creating floors.</summary>
/// <remarks>
/// <para><b>Implementations:</b></para>
/// <list type="bullet">
/// <item><description><see cref="DxfToRevit.Core.InMemory.InMemoryFloorCreator"/> — in-memory host for tests.</description></item>
/// <item><description><c>DxfToRevit.Revit.Floors.RevitFloorCreator</c> — creates Revit floors.</description></item>
/// </list>
/// <para>
/// Data flow: closed outlines on the floor layers → <see cref="DxfFloorReader"/> →
/// <see cref="FloorInterpreter"/> → <see cref="FloorCreationRequestFactory"/> →
/// <see cref="FloorCreationRequest"/> → this interface.
/// </para>
/// </remarks>
public interface IFloorCreator
{
    /// <summary>Creates a single floor.</summary>
    /// <param name="request">Outline, type and height.</param>
    /// <returns>Success with the host element id, or a failure message.</returns>
    FloorCreationResult CreateFloor(FloorCreationRequest request);

    /// <summary>Creates several floors in order.</summary>
    /// <param name="requests">Floor requests.</param>
    /// <returns>One result per request, in the same order.</returns>
    IReadOnlyList<FloorCreationResult> CreateFloors(IEnumerable<FloorCreationRequest> requests);
}
