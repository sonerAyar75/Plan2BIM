namespace Plan2BIM.Core.Import;

/// <summary>What a module plans to create, and what it skips because it is already in the model.</summary>
/// <param name="ToCreate">Number of elements the module will try to create.</param>
/// <param name="Skipped">Elements already in the model, per category.</param>
public sealed record class ImportModulePlan(int ToCreate, IReadOnlyDictionary<ImportCategory, int> Skipped)
{
    /// <summary>
    /// Elements the module will try to create, per category; empty when the module does not say.
    /// Elements that are only worked out while creating (room finishes, thresholds) are estimates.
    /// </summary>
    public IReadOnlyDictionary<ImportCategory, int> ToCreateByCategory { get; init; } = new Dictionary<ImportCategory, int>();

    /// <summary>A plan that creates nothing and skips nothing.</summary>
    public static ImportModulePlan Nothing { get; } = new(0, new Dictionary<ImportCategory, int>());
}
