namespace DxfToRevit.Core.Floors;

/// <summary>A slab step found by <see cref="SlabStepPlanner"/>.</summary>
/// <param name="Step">The step as a slab of its own, with its top offset.</param>
/// <param name="Parent">The slab it is cut from.</param>
/// <param name="DropMm">How far it lies below (negative) or above the parent slab, in millimetres.</param>
/// <param name="Source">What gave the drop, for the summary: <c>slab level -0.25</c> or <c>level mark -0.15</c>.</param>
public sealed record class SlabStepPlan(SlabModel Step, SlabModel Parent, double DropMm, string Source);
