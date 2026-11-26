using DxfToRevit.Core.Import;

namespace DxfToRevit.Core.Floors;

/// <summary>
/// Turns the slabs and finishes that passed the checks into creation requests: the slab top at
/// the level, the finish top at level + build-up (the finished floor), and the type of each floor (slab thickness, or
/// finish and screed with the template type of its code).
/// </summary>
public sealed class FloorCreationRequestFactory
{
    private readonly ImportSessionOptions _session;
    private readonly FloorImportOptions _options;
    private readonly FloorBuildUpCalculator _buildUp;

    /// <summary>Creates the factory.</summary>
    /// <param name="session">Session options; floors are placed on <see cref="ImportSessionOptions.BaseLevelName"/>.</param>
    /// <param name="options">Floor options.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public FloorCreationRequestFactory(ImportSessionOptions session, FloorImportOptions options)
    {
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _buildUp = new FloorBuildUpCalculator(options.BuildUpDepthMm, options.MinScreedMm);
    }

    /// <summary>The requests of an interpretation: slabs first, then finishes.</summary>
    /// <param name="interpretation">Checked slabs and finishes.</param>
    /// <exception cref="ArgumentNullException"><paramref name="interpretation"/> is <c>null</c>.</exception>
    public IReadOnlyList<FloorCreationRequest> FromInterpretation(FloorInterpretation interpretation)
    {
        ArgumentNullException.ThrowIfNull(interpretation);

        var requests = new List<FloorCreationRequest>();
        foreach (SlabModel slab in interpretation.Slabs)
        {
            requests.Add(new FloorCreationRequest(
                slab.Id, FloorLayerKind.Slab, slab.Boundary,
                FloorTypeProperties.Slab(_options.SlabTypeKey, slab.ThicknessMm),
                _session.BaseLevelName, _buildUp.SlabTopOffsetMm, slab.SourceLayer, slab.Handle));
        }

        foreach (FloorFinishPlan plan in interpretation.Finishes)
        {
            FloorFinishModel finish = plan.Finish;
            requests.Add(new FloorCreationRequest(
                finish.Id, FloorLayerKind.Finish, finish.Boundary,
                FloorTypeProperties.Finish(_options.FinishTypeMap.Resolve(finish.Code), finish.Code, plan.BuildUp),
                _session.BaseLevelName, _buildUp.FinishTopOffsetMm, finish.SourceLayer, finish.Handle));
        }

        return requests;
    }
}
