namespace Plan2BIM.Core.Drawings;

/// <summary>A layer of a drawing.</summary>
/// <param name="Name">Layer name.</param>
/// <param name="IsOn">Whether the layer is switched on.</param>
/// <param name="IsFrozen">Whether the layer is frozen.</param>
public sealed record class DrawingLayer(string Name, bool IsOn = true, bool IsFrozen = false)
{
    /// <summary>Whether what is on the layer is not shown: the layer is switched off or frozen.</summary>
    public bool IsHidden => !IsOn || IsFrozen;
}
