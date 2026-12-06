using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Pipeline;

namespace Plan2BIM.Core.Walls;

/// <summary>
/// Reads a drawing file (or an already read drawing), extracts its lines and classifies them by
/// layer, producing <see cref="ClassifiedLine"/>s.
/// </summary>
public sealed class LineImportService
{
    private readonly DrawingReader? _drawingReader;
    private readonly PlanGeometryReader _geometryReader;
    private readonly LineClassificationService _classificationService;

    /// <summary>Creates the service with default collaborators; files are read with <see cref="DrawingReader.Default"/>.</summary>
    public LineImportService()
        : this(null, new PlanGeometryReader(), new LineClassificationService())
    {
    }

    /// <summary>Primary constructor for composition / dependency injection.</summary>
    /// <param name="drawingReader">Reads drawing files; <see cref="DrawingReader.Default"/> when <c>null</c>.</param>
    /// <param name="geometryReader">Extracts the lines.</param>
    /// <param name="classificationService">Classifies lines by layer.</param>
    /// <exception cref="ArgumentNullException">A required collaborator is <c>null</c>.</exception>
    public LineImportService(
        DrawingReader? drawingReader,
        PlanGeometryReader geometryReader,
        LineClassificationService classificationService)
    {
        _drawingReader = drawingReader;
        _geometryReader = geometryReader ?? throw new ArgumentNullException(nameof(geometryReader));
        _classificationService = classificationService ?? throw new ArgumentNullException(nameof(classificationService));
    }

    /// <summary>Reads the file, extracts its lines and classifies them by layer.</summary>
    /// <param name="filePath">Path of the drawing file.</param>
    /// <returns>Classified lines.</returns>
    /// <exception cref="ArgumentException">The path is empty.</exception>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file could not be read.</exception>
    public IReadOnlyList<ClassifiedLine> Import(string filePath) =>
        Import((_drawingReader ?? DrawingReader.Default).Read(filePath));

    /// <summary>
    /// Extracts and classifies the lines of an already read drawing, so the same file does not
    /// have to be read again.
    /// </summary>
    /// <param name="drawing">The drawing.</param>
    /// <returns>Classified lines.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="drawing"/> is <c>null</c>.</exception>
    public IReadOnlyList<ClassifiedLine> Import(PlanDrawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        var lines = _geometryReader.ReadLines(drawing);
        return _classificationService.Classify(lines);
    }
}
