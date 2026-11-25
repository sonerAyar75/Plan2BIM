namespace DxfToRevit.Core.Floors;

/// <summary>Severity of a <see cref="FloorIssue"/>.</summary>
public enum FloorIssueSeverity
{
    /// <summary>The floor is created; the user should check it.</summary>
    Warning,

    /// <summary>The floor is not created.</summary>
    Error
}
