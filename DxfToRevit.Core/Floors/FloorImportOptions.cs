using DxfToRevit.Core.Import;

namespace DxfToRevit.Core.Floors;

/// <summary>How slabs and finishes are imported; set by the host in <see cref="ImportPlanContext.Options"/>.</summary>
public sealed class FloorImportOptions
{
    /// <summary>Height from the slab top (the storey level) to the finished floor, in millimetres.</summary>
    public double BuildUpDepthMm { get; init; } = FloorBuildUpCalculator.DefaultBuildUpDepthMm;

    /// <summary>Thinnest screed that does not raise a warning, in millimetres.</summary>
    public double MinScreedMm { get; init; } = FloorBuildUpCalculator.DefaultMinScreedMm;

    /// <summary>Host floor type slab types are made from; <c>null</c> for the host default.</summary>
    public string? SlabTypeKey { get; init; }

    /// <summary>Finish code → host floor type that finish types are made from.</summary>
    public FloorFinishTypeMap FinishTypeMap { get; init; } = FloorFinishTypeMap.Empty;

    /// <summary>
    /// Whether texts on finish layers lay their finish over the rooms of the model (see
    /// <see cref="RoomFinishMatcher"/>); without it they are not used.
    /// </summary>
    public bool UseRoomLabels { get; init; } = true;

    /// <summary>Whether the doorways (doors and passages) get a threshold of screed and finish.</summary>
    public bool CreateThresholds { get; init; } = true;

    /// <summary>
    /// Finish of every threshold, for example <c>MARBLE</c>; <c>null</c> to take the finish of the
    /// room the door opens into.
    /// </summary>
    public string? ThresholdCode { get; init; }

    /// <summary>Thickness of <see cref="ThresholdCode"/> without the screed, in millimetres.</summary>
    public double ThresholdThicknessMm { get; init; } = 20;
}
