namespace DxfToRevit.Core.Floors;

/// <summary>What <see cref="FloorInterpreter"/> made of the slabs and finishes of a drawing.</summary>
/// <param name="Slabs">Slabs to create.</param>
/// <param name="Finishes">Finishes to create, with their build-up.</param>
/// <param name="Issues">Reading and checking issues; errors name the floors that are left out.</param>
public sealed record FloorInterpretation(
    IReadOnlyList<SlabModel> Slabs,
    IReadOnlyList<FloorFinishPlan> Finishes,
    IReadOnlyList<FloorIssue> Issues);
