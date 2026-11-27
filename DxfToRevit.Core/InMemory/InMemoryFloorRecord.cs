using DxfToRevit.Core.Floors;

namespace DxfToRevit.Core.InMemory;

/// <summary>A floor stored in an <see cref="InMemoryBuildingModel"/>.</summary>
/// <param name="HostElementId">Host id assigned by the model (for example <c>FL-0001</c>).</param>
/// <param name="Request">The request the floor was created from.</param>
public sealed record class InMemoryFloorRecord(string HostElementId, FloorCreationRequest Request);
