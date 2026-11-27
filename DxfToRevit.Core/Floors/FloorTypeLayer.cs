namespace DxfToRevit.Core.Floors;

/// <summary>One layer of a floor type.</summary>
/// <param name="Role">What the layer is.</param>
/// <param name="ThicknessMm">Thickness in millimetres.</param>
public sealed record class FloorTypeLayer(FloorTypeLayerRole Role, double ThicknessMm);
