using Plan2BIM.Core.Import;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// What <see cref="FloorImportModule.Plan"/> prepared for the floors worked out while creating (room
/// finishes, zones, raised floors, slopes, ramps and thresholds), used in <see cref="FloorImportModule.Create"/>.
/// </summary>
/// <param name="Interpretation">The floors of the drawing, interpreted.</param>
/// <param name="DrawnFinishes">The finishes drawn as outlines.</param>
/// <param name="Factory">Turns the plans into creation requests.</param>
/// <param name="LevelName">The level the rooms are placed on.</param>
/// <param name="Existing">The elements already in the model, when those are skipped; otherwise <c>null</c>.</param>
/// <param name="Doorways">The doorways that may get a threshold.</param>
/// <param name="BuildUp">Works out the screed under a finish.</param>
/// <param name="ThresholdFinish">The fixed threshold finish, or <c>null</c> to take the finish of a side.</param>
/// <param name="UseRoomLabels">Whether room labels give whole rooms their finish.</param>
internal sealed record class RoomFinishWork(
    FloorInterpretation Interpretation,
    IReadOnlyList<FloorFinishModel> DrawnFinishes,
    FloorCreationRequestFactory Factory,
    string? LevelName,
    ExistingElementMatcher? Existing,
    IReadOnlyList<ThresholdModel> Doorways,
    FloorBuildUpCalculator BuildUp,
    (string Code, double ThicknessMm)? ThresholdFinish,
    bool UseRoomLabels)
{
    /// <summary>The level marks that do not stand in a drawn finish or a sloped area: those are for the rooms.</summary>
    public List<LevelMark> RoomMarks() =>
        Interpretation.LevelMarks
            .Where(m => !DrawnFinishes.Any(f => f.Boundary.Contains(m.PositionMm, 1.0)) &&
                        !Interpretation.Slopes.Any(s => s.Area.Loop.Contains(m.PositionMm, 1.0)) &&
                        !Interpretation.Ramps.Any(r => r.Area.Loop.Contains(m.PositionMm, 1.0)))
            .ToList();

    /// <summary>A level offset as the level written in the drawing (<c>+0.20</c>), or in cm without marks.</summary>
    public string FormatLevel(double offsetMm) =>
        Interpretation.LevelDatumMm is double datum
            ? LevelMarkParser.Format(datum + offsetMm)
            : $"{offsetMm / 10.0:+0.#;-0.#} cm";
}
