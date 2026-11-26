using DxfToRevit.Core.Floors;
using DxfToRevit.Revit.Common;

namespace DxfToRevit.Revit.Floors;

/// <summary>
/// <see cref="IFloorCreator"/> that creates Revit floors through an injected
/// <see cref="IRevitDocumentContext"/>. Without a context every request fails.
/// </summary>
public sealed class RevitFloorCreator : IFloorCreator
{
    private readonly IRevitDocumentContext _documentContext;

    /// <summary>Creates the creator; without a context, <see cref="NullRevitDocumentContext"/> is used.</summary>
    /// <param name="documentContext">Document context to write to.</param>
    public RevitFloorCreator(IRevitDocumentContext? documentContext = null)
    {
        _documentContext = documentContext ?? NullRevitDocumentContext.Instance;
    }

    /// <summary>The bound document context.</summary>
    public IRevitDocumentContext DocumentContext => _documentContext;

    /// <inheritdoc />
    public FloorCreationResult CreateFloor(FloorCreationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!_documentContext.IsAvailable)
        {
            return FloorCreationResult.Fail(
                request.Id,
                "RevitFloorCreator: Document context is not available. " +
                "Inject RevitApiDocumentContext or use InMemoryFloorCreator in unit tests.");
        }

        return _documentContext.CreateFloor(request);
    }

    /// <inheritdoc />
    public IReadOnlyList<FloorCreationResult> CreateFloors(IEnumerable<FloorCreationRequest> requests)
    {
        ArgumentNullException.ThrowIfNull(requests);
        return requests.Select(CreateFloor).ToList();
    }
}
