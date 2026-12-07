namespace Plan2BIM.Core.Floors;

/// <summary>
/// The floor choices of the user, starting from the default settings: the storey build-up and the thinnest
/// screed (in centimetres, as in the layer names), the slab type and the finish type map.
/// <see cref="ToOptions"/> turns them into the options of <see cref="FloorImportModule"/>.
/// </summary>
public sealed class FloorImportSettings
{
    /// <summary>Height from the slab top (the storey level) to the finished floor (cm).</summary>
    public double BuildUpDepthCm { get; set; } = FloorBuildUpCalculator.DefaultBuildUpDepthMm / 10.0;

    /// <summary>Thinnest screed that does not raise a warning (cm).</summary>
    public double MinScreedCm { get; set; } = FloorBuildUpCalculator.DefaultMinScreedMm / 10.0;

    /// <summary>Host floor type slab types are made from; <c>null</c> for the host default.</summary>
    public string? SlabTypeKey { get; set; }

    /// <summary>Finish code → host floor type.</summary>
    public FloorFinishTypeMap FinishTypeMap { get; set; } = FloorFinishTypeMap.Empty;

    /// <summary>Whether texts on finish layers lay their finish over the rooms of the model.</summary>
    public bool UseRoomLabels { get; set; } = true;

    /// <summary>Whether doorways get a threshold.</summary>
    public bool CreateThresholds { get; set; } = true;

    /// <summary>Finish of every threshold (for example <c>MARBLE</c>); <c>null</c> for the finish of the room the door opens into.</summary>
    public string? ThresholdCode { get; set; }

    /// <summary>Thickness of <see cref="ThresholdCode"/> without the screed (cm).</summary>
    public double ThresholdThicknessCm { get; set; } = 2;

    /// <summary>The options of <see cref="FloorImportModule"/> for these choices.</summary>
    public FloorImportOptions ToOptions() => new()
    {
        BuildUpDepthMm = BuildUpDepthCm * 10.0,
        MinScreedMm = MinScreedCm * 10.0,
        SlabTypeKey = string.IsNullOrWhiteSpace(SlabTypeKey) ? null : SlabTypeKey,
        FinishTypeMap = FinishTypeMap,
        UseRoomLabels = UseRoomLabels,
        CreateThresholds = CreateThresholds,
        ThresholdCode = string.IsNullOrWhiteSpace(ThresholdCode) ? null : ThresholdCode.Trim().ToUpperInvariant(),
        ThresholdThicknessMm = ThresholdThicknessCm * 10.0
    };
}
