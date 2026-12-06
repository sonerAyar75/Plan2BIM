namespace Plan2BIM.Core.Pipeline;

/// <summary>Where the unit a drawing is read in came from.</summary>
public enum DrawingUnitSource
{
    /// <summary>The user chose it.</summary>
    Chosen,

    /// <summary>Measured from the drawing: the wall faces are as far apart as their layers say.</summary>
    Measured,

    /// <summary>Declared by the file (<c>INSUNITS</c>); nothing could be measured.</summary>
    File,

    /// <summary>Neither measured nor declared: millimetres are assumed.</summary>
    Assumed
}
