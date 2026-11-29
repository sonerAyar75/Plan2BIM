namespace DxfToRevit.Core.Floors;

/// <summary>
/// The floor type a request needs: its layers from top to bottom and the host type it is made
/// from. A slab has one structure layer; a finish has the finish on top of its screed.
/// </summary>
/// <remarks>
/// The host finds or makes a type with exactly these layers. The template type gives the
/// materials (and, in Revit, the family and the other type settings); without one the host uses
/// its default floor type.
/// </remarks>
public sealed class FloorTypeProperties
{
    /// <summary>Creates the type description.</summary>
    /// <param name="templateTypeKey">Host type the new type is made from; <c>null</c> for the host default.</param>
    /// <param name="layers">Layers from top to bottom (at least one).</param>
    /// <param name="finishCode">Finish code of a finish type, for example <c>CARPET</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="layers"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">There is no layer.</exception>
    public FloorTypeProperties(string? templateTypeKey, IReadOnlyList<FloorTypeLayer> layers, string? finishCode = null)
    {
        ArgumentNullException.ThrowIfNull(layers);
        if (layers.Count == 0)
            throw new ArgumentException("A floor type needs at least one layer.", nameof(layers));

        TemplateTypeKey = string.IsNullOrWhiteSpace(templateTypeKey) ? null : templateTypeKey.Trim();
        Layers = layers.ToList().AsReadOnly();
        FinishCode = string.IsNullOrWhiteSpace(finishCode) ? null : finishCode.Trim();
    }

    /// <summary>Host type the new type is made from; <c>null</c> for the host default.</summary>
    public string? TemplateTypeKey { get; }

    /// <summary>Layers from top to bottom.</summary>
    public IReadOnlyList<FloorTypeLayer> Layers { get; }

    /// <summary>Finish code of a finish type, otherwise <c>null</c>.</summary>
    public string? FinishCode { get; }

    /// <summary>
    /// Whether the type is for the thresholds under doors: a type of its own, so all thresholds
    /// can be given another type (marble) in the host at once.
    /// </summary>
    public bool IsThreshold { get; private init; }

    /// <summary>Material of a fill body of a raised floor (<c>BRICK</c>, <c>FILL</c>); <c>null</c> for other floors.</summary>
    public string? FillCode { get; private init; }

    /// <summary>Whether the screed is variable, so that the floor's top can slope (a shower); see <see cref="FloorShape"/>.</summary>
    public bool IsSloped { get; private init; }

    /// <summary>The same type with a variable screed, for a sloped floor.</summary>
    public FloorTypeProperties Sloped() =>
        new(TemplateTypeKey, Layers, FinishCode) { IsThreshold = IsThreshold, FillCode = FillCode, IsSloped = true };

    /// <summary>The type of a threshold: a finish type of its own (see <see cref="IsThreshold"/>).</summary>
    /// <param name="templateTypeKey">Host type to make it from, or <c>null</c>.</param>
    /// <param name="finishCode">Finish code.</param>
    /// <param name="buildUp">Finish and screed thicknesses.</param>
    /// <exception cref="ArgumentNullException"><paramref name="buildUp"/> is <c>null</c>.</exception>
    public static FloorTypeProperties Threshold(string? templateTypeKey, string finishCode, FloorBuildUp buildUp)
    {
        FloorTypeProperties finish = Finish(templateTypeKey, finishCode, buildUp);
        return new FloorTypeProperties(finish.TemplateTypeKey, finish.Layers, finish.FinishCode) { IsThreshold = true };
    }

    /// <summary>Total thickness in millimetres.</summary>
    public double TotalThicknessMm => Layers.Sum(l => l.ThicknessMm);

    /// <summary>
    /// The type of the fill body of a raised floor: one layer of the fill's thickness, made from the
    /// slab template type, named after the fill's material.
    /// </summary>
    /// <param name="templateTypeKey">Template type key; <c>null</c> for the default type.</param>
    /// <param name="fillCode">Material of the fill (<c>BRICK</c>, <c>FILL</c>).</param>
    /// <param name="thicknessMm">Fill thickness in millimetres.</param>
    public static FloorTypeProperties Fill(string? templateTypeKey, string fillCode, double thicknessMm) =>
        new(templateTypeKey, new[] { new FloorTypeLayer(FloorTypeLayerRole.Structure, thicknessMm) }) { FillCode = fillCode };

    /// <summary>The type of a slab: one structure layer.</summary>
    /// <param name="templateTypeKey">Host type to make it from, or <c>null</c>.</param>
    /// <param name="thicknessMm">Slab thickness in millimetres.</param>
    public static FloorTypeProperties Slab(string? templateTypeKey, double thicknessMm) =>
        new(templateTypeKey, new[] { new FloorTypeLayer(FloorTypeLayerRole.Structure, thicknessMm) });

    /// <summary>The type of a finish: the finish on top of its screed (no screed layer when there is none).</summary>
    /// <param name="templateTypeKey">Host type to make it from, or <c>null</c>.</param>
    /// <param name="finishCode">Finish code.</param>
    /// <param name="buildUp">Finish and screed thicknesses.</param>
    /// <exception cref="ArgumentNullException"><paramref name="buildUp"/> is <c>null</c>.</exception>
    public static FloorTypeProperties Finish(string? templateTypeKey, string finishCode, FloorBuildUp buildUp)
    {
        ArgumentNullException.ThrowIfNull(buildUp);

        var layers = new List<FloorTypeLayer> { new(FloorTypeLayerRole.Finish, buildUp.FinishThicknessMm) };
        if (buildUp.HasScreed)
            layers.Add(new FloorTypeLayer(FloorTypeLayerRole.Screed, buildUp.ScreedThicknessMm));
        return new FloorTypeProperties(templateTypeKey, layers, finishCode);
    }

    /// <summary>Thickness of the layers of a role (0 when there is none).</summary>
    /// <param name="role">Layer role.</param>
    public double ThicknessOf(FloorTypeLayerRole role) =>
        Layers.Where(l => l.Role == role).Sum(l => l.ThicknessMm);
}
