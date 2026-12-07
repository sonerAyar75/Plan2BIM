namespace Plan2BIM.Core.Layers;

/// <summary>The user's layer map, starting from the user layer map of the default settings, and the file it was last loaded from or saved to.</summary>
public sealed class LayerImportSettings
{
    /// <summary>The user's layer names read as Plan2BIM layers.</summary>
    public LayerMap Map { get; set; } = LayerMap.Empty;

    /// <summary>Last layer map file loaded or saved; <c>null</c> when none.</summary>
    public string? MapFilePath { get; set; }
}
