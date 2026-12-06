namespace Plan2BIM.Core.Drawings;

/// <summary>
/// The length unit of a drawing: what one drawing unit stands for. Plan2BIM works in millimetres;
/// a drawing in another unit is scaled before it is read (see <see cref="DrawingUnits"/>).
/// </summary>
public enum DrawingUnit
{
    /// <summary>Not given by the file (unitless) or a unit Plan2BIM does not use.</summary>
    Unknown,

    /// <summary>Millimetres.</summary>
    Millimetres,

    /// <summary>Centimetres.</summary>
    Centimetres,

    /// <summary>Decimetres.</summary>
    Decimetres,

    /// <summary>Metres.</summary>
    Metres,

    /// <summary>Inches.</summary>
    Inches,

    /// <summary>Feet.</summary>
    Feet
}
