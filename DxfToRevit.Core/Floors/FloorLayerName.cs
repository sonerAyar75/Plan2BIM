namespace DxfToRevit.Core.Floors;

/// <summary>
/// The meaning of a floor layer name, read by <see cref="FloorLayerRule"/>.
/// </summary>
/// <param name="Kind">Slab or finish.</param>
/// <param name="Code">Finish code in upper case (for example <c>CARPET</c>); <c>null</c> for slabs.</param>
/// <param name="ThicknessMm">Slab thickness, or finish thickness without the screed, in millimetres.</param>
public sealed record class FloorLayerName(FloorLayerKind Kind, string? Code, double ThicknessMm);
