namespace DxfToRevit.Core.Floors;

/// <summary>One row of the finish type map.</summary>
/// <param name="Code">Finish code from the layer name, or <c>*</c> for the default row.</param>
/// <param name="TypeKey">Host floor type the finish type is made from (its materials and settings).</param>
public sealed record class FloorFinishTypeMapEntry(string Code, string TypeKey);
