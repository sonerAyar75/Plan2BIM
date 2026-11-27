namespace DxfToRevit.Core.Floors;

/// <summary>A room label that passed the checks, with the screed of its finish worked out.</summary>
/// <param name="Label">The label read from the drawing.</param>
/// <param name="BuildUp">Screed and finish thicknesses.</param>
public sealed record class RoomFinishPlan(RoomFinishLabel Label, FloorBuildUp BuildUp);
