namespace DxfToRevit.Core.Floors;

/// <summary>What a layer of a floor type is.</summary>
public enum FloorTypeLayerRole
{
    /// <summary>The reinforced concrete of a slab.</summary>
    Structure,

    /// <summary>The screed under a finish.</summary>
    Screed,

    /// <summary>The finish on top (carpet, ceramic, parquet, ...).</summary>
    Finish
}
