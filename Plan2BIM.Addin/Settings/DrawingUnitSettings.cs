using Plan2BIM.Core.Drawings;

namespace Plan2BIM.Addin.Settings;

/// <summary>The unit the user chose for the drawings; automatic unless chosen.</summary>
internal sealed class DrawingUnitSettings
{
    /// <summary>The chosen unit; <c>null</c> to decide it from each drawing (automatic).</summary>
    public DrawingUnit? Unit { get; set; }
}
