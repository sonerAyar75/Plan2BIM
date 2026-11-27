namespace DxfToRevit.Core.Import;

/// <summary>How a summary section reads: plain information, a warning, or something not imported.</summary>
public enum ImportReportSeverity
{
    /// <summary>What was done; shown as plain text.</summary>
    Info,

    /// <summary>Imported, but the user should look at it; shown in red.</summary>
    Warning,

    /// <summary>Something was not imported; shown in red, and the import counts as incomplete.</summary>
    Error
}

/// <summary>A titled list of lines a module adds to the import summary (for example marker warnings).</summary>
/// <param name="Title">Section title, without the count.</param>
/// <param name="Count">Number shown after the title.</param>
/// <param name="Lines">Lines of the section.</param>
/// <param name="Severity">Whether the section informs, warns, or reports something not imported.</param>
public sealed record class ImportReportSection(string Title, int Count, IReadOnlyList<string> Lines, ImportReportSeverity Severity)
{
    /// <summary>Whether the section means that something was not imported.</summary>
    public bool IsError => Severity == ImportReportSeverity.Error;
}
