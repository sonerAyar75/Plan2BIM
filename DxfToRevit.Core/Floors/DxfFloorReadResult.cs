namespace DxfToRevit.Core.Floors;

/// <summary>What <see cref="DxfFloorReader"/> found in a drawing.</summary>
/// <param name="Slabs">Structural slabs.</param>
/// <param name="Finishes">Floor finishes.</param>
/// <param name="Issues">Layers that could not be read and open polylines.</param>
public sealed record DxfFloorReadResult(
    IReadOnlyList<SlabModel> Slabs,
    IReadOnlyList<FloorFinishModel> Finishes,
    IReadOnlyList<FloorIssue> Issues);
