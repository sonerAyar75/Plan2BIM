using System.IO;
using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.Layers;
using Plan2BIM.Core.Openings;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// The import choices of the user: which categories, the column options, the door and window
/// options and the floor options. One instance (<see cref="Session"/>) is kept for the Revit session
/// and passed to the dialogs and commands, which therefore do not depend on global state. It starts
/// from the user's defaults (<see cref="UserDefaults"/>), kept on disk at <see cref="DefaultsPath"/>.
/// </summary>
internal sealed class ImportSettings
{
    private static readonly Lazy<ImportSettings> SessionInstance = new(LoadSession);

    /// <summary>The choices kept for the current Revit session, starting from the user's defaults.</summary>
    public static ImportSettings Session => SessionInstance.Value;

    /// <summary>The file of the default settings: <c>UserDefaults.json</c> in the <c>Plan2BIM</c> folder of the application data (<c>%APPDATA%</c>).</summary>
    public static string DefaultsPath { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ProductInfo.Name, "UserDefaults.json");

    /// <summary>
    /// A file in the folder of the default settings, for the file dialogs: with a full path they
    /// open in that folder rather than in the last folder Windows remembers. The folder is created
    /// when it does not exist yet.
    /// </summary>
    /// <param name="fileName">File name, for example <c>UserLayerMap.txt</c>.</param>
    /// <returns>The full path of the file; it need not exist.</returns>
    public static string SettingsFile(string fileName)
    {
        string folder = Path.GetDirectoryName(DefaultsPath) ?? string.Empty;
        try
        {
            Directory.CreateDirectory(folder);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The dialog then opens where Windows chooses; nothing else depends on the folder.
        }

        return Path.Combine(folder, fileName);
    }

    /// <summary>Which categories are imported and whether elements already in the model are skipped.</summary>
    public ImportSelectionSettings Selection { get; } = new();

    /// <summary>Column options.</summary>
    public ColumnImportSettings Columns { get; } = new();

    /// <summary>Door, window and opening options.</summary>
    public OpeningImportSettings Openings { get; } = new();

    /// <summary>Slab and floor finish options.</summary>
    public FloorImportSettings Floors { get; } = new();

    /// <summary>The user's layer names read as Plan2BIM layers.</summary>
    public LayerImportSettings Layers { get; } = new();

    /// <summary>The unit of the drawings: automatic or chosen.</summary>
    public DrawingUnitSettings Units { get; } = new();

    /// <summary>Height of walls without a top level, in millimetres.</summary>
    public double UnconnectedHeightMm { get; set; } = 3000;

    /// <summary>
    /// Takes the user's defaults. The user's layer map and door and window type files are read when
    /// they exist; a file that is missing or has errors leaves its map empty.
    /// </summary>
    /// <param name="defaults">The user's defaults.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="defaults"/> is <c>null</c>.</exception>
    public void Apply(UserDefaults defaults)
    {
        ArgumentNullException.ThrowIfNull(defaults);

        Units.Unit = defaults.Unit;
        UnconnectedHeightMm = defaults.UnconnectedHeightMm > 0 ? defaults.UnconnectedHeightMm : 3000;
        Selection.SkipExisting = defaults.SkipExisting;
        Selection.SetExcludedKeys(defaults.ExcludedCategories);

        Layers.MapFilePath = Blank(defaults.UserLayerMapPath);
        Layers.Map = LayerMap.Empty;
        if (Layers.MapFilePath is string layerPath && File.Exists(layerPath))
        {
            LayerMap map = LayerMapFile.Read(layerPath, out IReadOnlyList<string> errors);
            if (errors.Count == 0)
                Layers.Map = map;
        }

        Columns.CircularMode = defaults.CircularColumns;
        Columns.CircularTypeKey = Blank(defaults.CircularColumnType);
        Columns.SquareTypeKey = Blank(defaults.SquareColumnType);
        Columns.IncludeFreeform = defaults.IncludeFreeformColumns;
        Columns.FreeformAsFamily = defaults.FreeformColumnsAsFamily;

        Openings.DoorHeightCm = defaults.DoorHeightCm;
        Openings.WindowHeightCm = defaults.WindowHeightCm;
        Openings.WindowSillCm = defaults.WindowSillCm;
        Openings.EmptyOpeningHeightCm = defaults.EmptyOpeningHeightCm;
        Openings.TypeMapFilePath = Blank(defaults.OpeningTypeMapPath);
        OpeningTypeMap types = OpeningTypeMap.Empty;
        if (Openings.TypeMapFilePath is string typePath && File.Exists(typePath))
        {
            OpeningTypeMapReadResult read = OpeningTypeMapFile.Read(typePath);
            if (read.Errors.Count == 0)
                types = read.Map;
        }

        // The default types chosen in Settings win over the * rows of the file.
        if (Blank(defaults.DefaultDoorType) is string door)
            types = types.WithDefault(OpeningCategory.Door, door);
        if (Blank(defaults.DefaultWindowType) is string window)
            types = types.WithDefault(OpeningCategory.Window, window);
        Openings.TypeMap = types;

        Floors.SlabTypeKey = Blank(defaults.SlabType);
        Floors.BuildUpDepthCm = defaults.BuildUpDepthCm;
        Floors.MinScreedCm = defaults.MinScreedCm;
        Floors.UseRoomLabels = defaults.UseRoomLabels;
        Floors.CreateThresholds = defaults.CreateThresholds;
        Floors.ThresholdCode = Blank(defaults.ThresholdCode);
        Floors.ThresholdThicknessCm = defaults.ThresholdThicknessCm;
    }

    /// <summary>The choices that are kept as the user's defaults (not the per-drawing and per-project ones).</summary>
    public UserDefaults ToDefaults() => new()
    {
        Unit = Units.Unit,
        UnconnectedHeightMm = UnconnectedHeightMm,
        SkipExisting = Selection.SkipExisting,
        ExcludedCategories = Selection.ExcludedKeys,
        UserLayerMapPath = Layers.MapFilePath,
        CircularColumns = Columns.CircularMode,
        CircularColumnType = Columns.CircularTypeKey,
        SquareColumnType = Columns.SquareTypeKey,
        IncludeFreeformColumns = Columns.IncludeFreeform,
        FreeformColumnsAsFamily = Columns.FreeformAsFamily,
        DoorHeightCm = Openings.DoorHeightCm,
        WindowHeightCm = Openings.WindowHeightCm,
        WindowSillCm = Openings.WindowSillCm,
        EmptyOpeningHeightCm = Openings.EmptyOpeningHeightCm,
        OpeningTypeMapPath = Openings.TypeMapFilePath,
        DefaultDoorType = Openings.TypeMap.DefaultOf(OpeningCategory.Door),
        DefaultWindowType = Openings.TypeMap.DefaultOf(OpeningCategory.Window),
        SlabType = Floors.SlabTypeKey,
        BuildUpDepthCm = Floors.BuildUpDepthCm,
        MinScreedCm = Floors.MinScreedCm,
        UseRoomLabels = Floors.UseRoomLabels,
        CreateThresholds = Floors.CreateThresholds,
        ThresholdCode = Floors.ThresholdCode,
        ThresholdThicknessCm = Floors.ThresholdThicknessCm
    };

    /// <summary>Writes <see cref="ToDefaults"/> to <see cref="DefaultsPath"/>.</summary>
    /// <returns>Why the file could not be written; <c>null</c> when it was written.</returns>
    public string? SaveAsDefaults()
    {
        try
        {
            ToDefaults().Write(DefaultsPath);
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return $"Default settings could not be saved to {DefaultsPath}: {ex.Message}";
        }
    }

    /// <summary>Why the user's defaults could not be read when the session started; <c>null</c> when they were.</summary>
    public static string? DefaultsReadError { get; private set; }

    /// <summary>New settings with the user's defaults read from <see cref="DefaultsPath"/>.</summary>
    /// <param name="error">Why the file could not be read (the built-in defaults are used); <c>null</c> when it was read or is missing.</param>
    public static ImportSettings LoadDefaults(out string? error)
    {
        var settings = new ImportSettings();
        settings.Apply(UserDefaults.Read(DefaultsPath, out error));
        return settings;
    }

    private static ImportSettings LoadSession()
    {
        ImportSettings settings = LoadDefaults(out string? error);
        DefaultsReadError = error;
        return settings;
    }

    private static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
}
