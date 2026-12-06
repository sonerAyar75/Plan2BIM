namespace Plan2BIM.Core.Drawings;

/// <summary>
/// Reads one kind of drawing file into a <see cref="PlanDrawing"/>. A source wraps the library
/// that understands the format (netDxf for DXF, ACadSharp for DWG); the rest of Plan2BIM sees only
/// the model, so a format can be added, or its library replaced, by adding or changing a source.
/// </summary>
public interface IDrawingSource
{
    /// <summary>Short name of the format, for messages (<c>DXF</c>).</summary>
    string Format { get; }

    /// <summary>File extensions the source reads, with the dot (<c>.dxf</c>).</summary>
    IReadOnlyList<string> Extensions { get; }

    /// <summary>Reads a file. Hidden layers are kept; <see cref="DrawingReader"/> leaves them out.</summary>
    /// <param name="filePath">Path of an existing file.</param>
    /// <returns>The drawing.</returns>
    /// <exception cref="InvalidDataException">The file could not be read.</exception>
    PlanDrawing Read(string filePath);
}
