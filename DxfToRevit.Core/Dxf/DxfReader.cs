using netDxf;

namespace DxfToRevit.Core.Dxf;

/// <summary>
/// Loads DXF files from disk into a netDxf <see cref="DxfDocument"/>, with path validation and
/// consistent error reporting; DWG files are read with ACadSharp and turned into the same document
/// (<see cref="DwgDocumentConverter"/>), so every reader works on both. Entities on layers switched
/// off or frozen are left out
/// (<see cref="DxfHiddenLayers"/>), as they are not shown in AutoCAD either.
/// </summary>
public sealed class DxfReader
{
    /// <summary>Whether entities on layers switched off or frozen are left out (default <c>true</c>).</summary>
    public bool SkipHiddenLayers { get; init; } = true;

    /// <summary>Loads a DXF file synchronously.</summary>
    /// <param name="filePath">Path of the DXF file.</param>
    /// <returns>The loaded document.</returns>
    /// <exception cref="ArgumentException"><paramref name="filePath"/> is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file could not be parsed as DXF.</exception>
    public DxfDocument Read(string filePath)
    {
        ValidatePath(filePath);
        return Prepare(LoadAny(filePath));
    }

    /// <summary>
    /// Loads a DXF file on a worker thread so large files do not block the UI thread.
    /// </summary>
    /// <param name="filePath">Path of the DXF file.</param>
    /// <param name="cancellationToken">Cancels the operation before loading starts.</param>
    /// <returns>The loaded document.</returns>
    /// <exception cref="ArgumentException"><paramref name="filePath"/> is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file could not be parsed as DXF.</exception>
    /// <exception cref="OperationCanceledException">The operation was cancelled before loading started.</exception>
    public async Task<DxfDocument> ReadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ValidatePath(filePath);

        return await Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Prepare(LoadAny(filePath));
        }, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Leaves out the entities on hidden layers, unless <see cref="SkipHiddenLayers"/> is off.</summary>
    private DxfDocument Prepare(DxfDocument document)
    {
        if (SkipHiddenLayers)
            DxfHiddenLayers.RemoveHiddenEntities(document);
        return document;
    }

    /// <summary>
    /// Entity types a DWG held that the readers do not use (hatches, dimensions, ...), with their
    /// counts, from the last DWG read; empty after a DXF.
    /// </summary>
    public IReadOnlyDictionary<string, int> SkippedDwgEntities { get; private set; } = new Dictionary<string, int>();

    /// <summary>Whether a path is a DWG file, read through <see cref="DwgDocumentConverter"/>.</summary>
    /// <param name="filePath">File path.</param>
    public static bool IsDwg(string? filePath) =>
        string.Equals(Path.GetExtension(filePath), ".dwg", StringComparison.OrdinalIgnoreCase);

    /// <summary>Loads a DXF with netDxf, or a DWG with ACadSharp turned into the same document.</summary>
    private DxfDocument LoadAny(string filePath)
    {
        if (!IsDwg(filePath))
        {
            SkippedDwgEntities = new Dictionary<string, int>();
            return Load(filePath);
        }

        DxfDocument document = DwgDocumentConverter.Read(filePath, out IReadOnlyDictionary<string, int> skipped);
        SkippedDwgEntities = skipped;
        return document;
    }

    /// <summary>Loads the document and wraps parser failures in <see cref="InvalidDataException"/>.</summary>
    private static DxfDocument Load(string filePath)
    {
        try
        {
            return DxfDocument.Load(filePath)
                   ?? throw new InvalidDataException($"DXF file could not be read: {filePath}");
        }
        catch (Exception ex) when (ex is not InvalidDataException and not FileNotFoundException)
        {
            throw new InvalidDataException($"DXF file could not be read or has an invalid format: {filePath}", ex);
        }
    }

    /// <summary>Checks that the path is non-empty and points to an existing file.</summary>
    private static void ValidatePath(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("DXF file path cannot be empty.", nameof(filePath));

        if (!File.Exists(filePath))
            throw new FileNotFoundException("DXF file was not found.", filePath);
    }
}
