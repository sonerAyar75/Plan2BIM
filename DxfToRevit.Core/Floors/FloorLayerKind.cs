namespace DxfToRevit.Core.Floors;

/// <summary>What a floor layer holds.</summary>
public enum FloorLayerKind
{
    /// <summary>The structural slab (<c>FLOOR-STRUCTURAL-&lt;cm&gt;</c>).</summary>
    Slab,

    /// <summary>A floor finish laid on screed (<c>FLOOR-FINISH-&lt;code&gt;-&lt;cm&gt;</c>).</summary>
    Finish
}
