namespace Plan2BIM.Addin;

/// <summary>
/// The product's displayed name, used in the ribbon, window titles and messages. Plan2BIM is the
/// successor of DxfToRevit, which is deprecated: it has its own add-in ids, install folder and
/// installer, so the two never upgrade or replace each other.
/// </summary>
internal static class ProductInfo
{
    /// <summary>Displayed product name.</summary>
    public const string Name = "Plan2BIM";

    /// <summary>Displayed product name with its host, as Autodesk asks add-ins to name themselves.</summary>
    public const string FullName = "Plan2BIM for Revit";
}
