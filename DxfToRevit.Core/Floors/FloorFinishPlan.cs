namespace DxfToRevit.Core.Floors;

/// <summary>A finish that passed the checks, with its screed worked out.</summary>
/// <param name="Finish">The finish read from the drawing.</param>
/// <param name="BuildUp">Screed and finish thicknesses.</param>
public sealed record class FloorFinishPlan(FloorFinishModel Finish, FloorBuildUp BuildUp);
