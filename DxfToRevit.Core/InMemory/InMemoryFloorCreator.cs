using DxfToRevit.Core.Floors;

namespace DxfToRevit.Core.InMemory;

/// <summary>
/// In-memory <see cref="IFloorCreator"/>: validates each request and records it in an
/// <see cref="InMemoryBuildingModel"/>, so the floor layers → floor flow is tested without Revit.
/// </summary>
public sealed class InMemoryFloorCreator : IFloorCreator
{
    private readonly InMemoryBuildingModel _model;
    private readonly FloorCreationValidator _validator;

    /// <summary>Creates the creator.</summary>
    /// <param name="model">Model that receives the created floors.</param>
    /// <param name="validator">Validator; a default validator is used when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="model"/> is <c>null</c>.</exception>
    public InMemoryFloorCreator(InMemoryBuildingModel model, FloorCreationValidator? validator = null)
    {
        _model = model ?? throw new ArgumentNullException(nameof(model));
        _validator = validator ?? new FloorCreationValidator();
    }

    /// <inheritdoc />
    public FloorCreationResult CreateFloor(FloorCreationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        string? error = _validator.Validate(request);
        if (error is not null)
            return FloorCreationResult.Fail(request.Id, error);

        string hostId = _model.AllocateFloorId();
        _model.AddFloor(new InMemoryFloorRecord(hostId, request));
        return FloorCreationResult.Ok(request.Id, hostId);
    }

    /// <inheritdoc />
    public IReadOnlyList<FloorCreationResult> CreateFloors(IEnumerable<FloorCreationRequest> requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        return requests.Select(CreateFloor).ToList();
    }
}
