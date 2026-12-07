using System.Text.Json;
using System.Text.Json.Serialization;
using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Drawings;

namespace Plan2BIM.Core.Import;

/// <summary>
/// The user's standard choices, kept on disk and used by every import in every project: each
/// import starts from them, and the user can change them for that import. Choices that belong to
/// one drawing or one project (levels, the mapping of a drawing's layers, door codes to the
/// project's types) are not defaults.
/// </summary>
public sealed record class UserDefaults
{
    /// <summary>The unit drawings are read in; <c>null</c> to find it from the walls.</summary>
    public DrawingUnit? Unit { get; init; }

    /// <summary>Height of walls without a top level, in millimetres.</summary>
    public double UnconnectedHeightMm { get; init; } = 3000;

    /// <summary>Whether elements already in the model are left as they are.</summary>
    public bool SkipExisting { get; init; } = true;

    /// <summary>Keys of the categories not checked when an import opens.</summary>
    public IReadOnlyList<string> ExcludedCategories { get; init; } = Array.Empty<string>();

    /// <summary>The user's layer map file, loaded for every import; <c>null</c> for none.</summary>
    public string? UserLayerMapPath { get; init; }

    /// <summary>How circular columns are made.</summary>
    public CircularColumnMode CircularColumns { get; init; } = CircularColumnMode.CircularFamily;

    /// <summary>Circular column type (<c>Family::Type</c>); <c>null</c> for the built-in one.</summary>
    public string? CircularColumnType { get; init; }

    /// <summary>Square column type (<c>Family::Type</c>) used in place of circular ones; <c>null</c> for the built-in one.</summary>
    public string? SquareColumnType { get; init; }

    /// <summary>Whether freeform columns are imported.</summary>
    public bool IncludeFreeformColumns { get; init; } = true;

    /// <summary>Whether freeform columns are made as column families (else as solids).</summary>
    public bool FreeformColumnsAsFamily { get; init; } = true;

    /// <summary>Door height for blocks without a height attribute, in centimetres.</summary>
    public double DoorHeightCm { get; init; } = Openings.OpeningDefinitionRegistry.DefaultDoorHeightCm;

    /// <summary>Window height for blocks without a height attribute, in centimetres.</summary>
    public double WindowHeightCm { get; init; } = Openings.OpeningDefinitionRegistry.DefaultWindowHeightCm;

    /// <summary>Window sill height for blocks without a sill attribute, in centimetres.</summary>
    public double WindowSillCm { get; init; } = Openings.OpeningDefinitionRegistry.DefaultWindowSillCm;

    /// <summary>Empty opening height for blocks without a height attribute, in centimetres.</summary>
    public double EmptyOpeningHeightCm { get; init; } = Openings.OpeningDefinitionRegistry.DefaultEmptyOpeningHeightCm;

    /// <summary>The user's door and window type file (codes to <c>Family::Type</c>), loaded for every import; <c>null</c> for none.</summary>
    public string? OpeningTypeMapPath { get; init; }

    /// <summary>Door type for codes without a type of their own (<c>Family::Type</c>); <c>null</c> for none.</summary>
    public string? DefaultDoorType { get; init; }

    /// <summary>Window type for codes without a type of their own (<c>Family::Type</c>); <c>null</c> for none.</summary>
    public string? DefaultWindowType { get; init; }

    /// <summary>Slab type (<c>Family::Type</c>); <c>null</c> for the project's default floor type.</summary>
    public string? SlabType { get; init; }

    /// <summary>Depth from the finished floor to the top of the slab, in centimetres.</summary>
    public double BuildUpDepthCm { get; init; } = Floors.FloorBuildUpCalculator.DefaultBuildUpDepthMm / 10.0;

    /// <summary>Thinnest screed, in centimetres.</summary>
    public double MinScreedCm { get; init; } = Floors.FloorBuildUpCalculator.DefaultMinScreedMm / 10.0;

    /// <summary>Whether a finish text in a room lays its finish over the whole room.</summary>
    public bool UseRoomLabels { get; init; } = true;

    /// <summary>Whether thresholds are laid under doors and passages.</summary>
    public bool CreateThresholds { get; init; } = true;

    /// <summary>Finish code of the thresholds; <c>null</c> to take the finish of the room the door opens into.</summary>
    public string? ThresholdCode { get; init; }

    /// <summary>Threshold thickness, in centimetres.</summary>
    public double ThresholdThicknessCm { get; init; } = 2;

    private static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    /// <summary>Reads the defaults from a file; the built-in defaults when it is missing or cannot be read.</summary>
    /// <param name="path">File path.</param>
    /// <param name="error">Why the file could not be read; <c>null</c> when it was read or is missing.</param>
    public static UserDefaults Read(string path, out string? error)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        error = null;
        if (!File.Exists(path))
            return new UserDefaults();

        try
        {
            return JsonSerializer.Deserialize<UserDefaults>(File.ReadAllText(path), Json) ?? new UserDefaults();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
        {
            error = $"Your defaults could not be read ({ex.Message}); the built-in defaults are used.";
            return new UserDefaults();
        }
    }

    /// <summary>Writes the defaults to a file (UTF-8 JSON); its folder is created when missing.</summary>
    /// <param name="path">File path.</param>
    public void Write(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        string? folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(folder))
            Directory.CreateDirectory(folder);
        File.WriteAllText(path, JsonSerializer.Serialize(this, Json));
    }
}
