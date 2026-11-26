namespace DxfToRevit.Core.Floors;

/// <summary>Rules a floor request must satisfy before it is sent to a host.</summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>The floor encloses at least <see cref="MinAreaMm2"/> (outline minus holes).</description></item>
/// <item><description>Every layer is at least <see cref="MinLayerThicknessMm"/> thick.</description></item>
/// </list>
/// </remarks>
public sealed class FloorCreationValidator
{
    /// <summary>Creates the validator.</summary>
    /// <param name="minAreaMm2">Smallest floor area (mm²).</param>
    /// <param name="minLayerThicknessMm">Thinnest layer (mm).</param>
    /// <exception cref="ArgumentOutOfRangeException">A limit is negative.</exception>
    public FloorCreationValidator(double minAreaMm2 = 10_000.0, double minLayerThicknessMm = 1.0)
    {
        if (minAreaMm2 < 0) throw new ArgumentOutOfRangeException(nameof(minAreaMm2));
        if (minLayerThicknessMm < 0) throw new ArgumentOutOfRangeException(nameof(minLayerThicknessMm));
        MinAreaMm2 = minAreaMm2;
        MinLayerThicknessMm = minLayerThicknessMm;
    }

    /// <summary>Smallest floor area in square millimetres.</summary>
    public double MinAreaMm2 { get; }

    /// <summary>Thinnest layer in millimetres.</summary>
    public double MinLayerThicknessMm { get; }

    /// <summary>Checks a request against the rules.</summary>
    /// <param name="request">Request to check.</param>
    /// <returns><c>null</c> when valid; otherwise a message.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="request"/> is <c>null</c>.</exception>
    public string? Validate(FloorCreationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        double area = request.Boundary.Area;
        if (area < MinAreaMm2)
            return $"Floor area must be at least {MinAreaMm2:0} mm² (got {area:0}).";

        FloorTypeLayer? thin = request.Type.Layers.FirstOrDefault(l => !(l.ThicknessMm >= MinLayerThicknessMm));
        if (thin is not null)
            return $"The {thin.Role.ToString().ToLowerInvariant()} layer must be at least {MinLayerThicknessMm:0.#} mm thick (got {thin.ThicknessMm:0.#}).";

        return null;
    }
}
