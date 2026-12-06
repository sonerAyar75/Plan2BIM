namespace Plan2BIM.Core.Drawings;

/// <summary>
/// Reads drawing files into <see cref="PlanDrawing"/>s with the source for each file extension,
/// with path checks and consistent errors. Entities on layers switched off or frozen are left out
/// (<see cref="PlanDrawing.WithoutHiddenLayers"/>), as they are not shown in the CAD program either.
/// </summary>
/// <remarks>
/// The sources are given by the host (the add-in, the console, the tests), so the core depends on
/// no CAD library: <c>new DrawingReader(new DxfDrawingSource(), new DwgDrawingSource())</c>. A
/// host that sets <see cref="Default"/> once can use the classes that read files without passing
/// a reader around.
/// </remarks>
public sealed class DrawingReader
{
    private static DrawingReader? _default;
    private readonly IReadOnlyList<IDrawingSource> _sources;

    /// <summary>Creates a reader.</summary>
    /// <param name="sources">The sources; the first one that reads an extension is used.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sources"/> is <c>null</c>.</exception>
    public DrawingReader(params IDrawingSource[] sources)
        : this((IEnumerable<IDrawingSource>)sources)
    {
    }

    /// <summary>Creates a reader.</summary>
    /// <param name="sources">The sources; the first one that reads an extension is used.</param>
    /// <exception cref="ArgumentNullException"><paramref name="sources"/> is <c>null</c>.</exception>
    public DrawingReader(IEnumerable<IDrawingSource> sources)
    {
        ArgumentNullException.ThrowIfNull(sources);
        _sources = sources.ToList();
    }

    /// <summary>
    /// The reader of the host, for classes that read files and were given no reader.
    /// </summary>
    /// <exception cref="InvalidOperationException">Read before the host set it.</exception>
    public static DrawingReader Default
    {
        get => _default ?? throw new InvalidOperationException(
            "No drawing reader is set: the host sets DrawingReader.Default with its drawing sources (DXF, DWG).");
        set => _default = value ?? throw new ArgumentNullException(nameof(value));
    }

    /// <summary>Whether entities on layers switched off or frozen are left out (default <c>true</c>).</summary>
    public bool SkipHiddenLayers { get; init; } = true;

    /// <summary>The sources of the reader.</summary>
    public IReadOnlyList<IDrawingSource> Sources => _sources;

    /// <summary>Extensions the reader reads, with the dot.</summary>
    public IEnumerable<string> Extensions => _sources.SelectMany(s => s.Extensions).Distinct(StringComparer.OrdinalIgnoreCase);

    /// <summary>The source that reads a file, by its extension; <c>null</c> when none does.</summary>
    /// <param name="filePath">File path.</param>
    public IDrawingSource? SourceFor(string? filePath)
    {
        string extension = Path.GetExtension(filePath ?? string.Empty);
        return _sources.FirstOrDefault(s => s.Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Reads a drawing file.</summary>
    /// <param name="filePath">Path of the file.</param>
    /// <returns>The drawing, hidden layers left out unless <see cref="SkipHiddenLayers"/> is off.</returns>
    /// <exception cref="ArgumentException"><paramref name="filePath"/> is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">No source reads the file, or it could not be read.</exception>
    public PlanDrawing Read(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("Drawing file path cannot be empty.", nameof(filePath));
        if (!File.Exists(filePath))
            throw new FileNotFoundException("Drawing file was not found.", filePath);

        IDrawingSource source = SourceFor(filePath) ?? throw new InvalidDataException(
            $"Plan2BIM cannot read {Path.GetExtension(filePath)} files: {filePath} (it reads {string.Join(", ", Extensions)}).");
        PlanDrawing drawing = source.Read(filePath);
        return SkipHiddenLayers ? drawing.WithoutHiddenLayers(out _) : drawing;
    }

    /// <summary>Reads a drawing file on a worker thread, so a large file does not block the UI thread.</summary>
    /// <param name="filePath">Path of the file.</param>
    /// <param name="cancellationToken">Cancels the operation before reading starts.</param>
    /// <returns>The drawing.</returns>
    /// <exception cref="ArgumentException"><paramref name="filePath"/> is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">No source reads the file, or it could not be read.</exception>
    /// <exception cref="OperationCanceledException">The operation was cancelled before reading started.</exception>
    public Task<PlanDrawing> ReadAsync(string filePath, CancellationToken cancellationToken = default) =>
        Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Read(filePath);
        }, cancellationToken);
}
