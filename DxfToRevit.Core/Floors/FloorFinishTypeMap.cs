namespace DxfToRevit.Core.Floors;

/// <summary>
/// Maps finish codes (<c>CARPET</c> of <c>FLOOR-FINISH-CARPET-2</c>) to host floor types. The
/// mapped type is a template: the import makes a type of it with the finish and screed
/// thicknesses of the drawing. A row with code <see cref="DefaultCode"/> is used for codes without
/// their own row.
/// </summary>
public sealed class FloorFinishTypeMap
{
    /// <summary>Code of the default row.</summary>
    public const string DefaultCode = "*";

    /// <summary>Creates a map.</summary>
    /// <param name="entries">Rows; rows with an empty code or type key are ignored, later duplicates win.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entries"/> is <c>null</c>.</exception>
    public FloorFinishTypeMap(IEnumerable<FloorFinishTypeMapEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        Entries = entries
            .Where(e => !string.IsNullOrWhiteSpace(e.Code) && !string.IsNullOrWhiteSpace(e.TypeKey))
            .Select(e => e with { Code = e.Code.Trim(), TypeKey = e.TypeKey.Trim() })
            .ToList()
            .AsReadOnly();
    }

    /// <summary>An empty map.</summary>
    public static FloorFinishTypeMap Empty { get; } = new(Array.Empty<FloorFinishTypeMapEntry>());

    /// <summary>Rows in the order they were given.</summary>
    public IReadOnlyList<FloorFinishTypeMapEntry> Entries { get; }

    /// <summary>
    /// A map with the rows of these codes replaced: a code with a type key gets that row, a code
    /// with <c>null</c> or an empty key loses its row. Rows of other codes are kept.
    /// </summary>
    /// <param name="rows">Code → type key, or <c>null</c> to remove the row.</param>
    /// <exception cref="ArgumentNullException"><paramref name="rows"/> is <c>null</c>.</exception>
    public FloorFinishTypeMap With(IReadOnlyDictionary<string, string?> rows)
    {
        ArgumentNullException.ThrowIfNull(rows);

        var codes = new HashSet<string>(rows.Keys.Select(k => k.Trim()), StringComparer.OrdinalIgnoreCase);
        IEnumerable<FloorFinishTypeMapEntry> kept = Entries.Where(e => !codes.Contains(e.Code));
        IEnumerable<FloorFinishTypeMapEntry> changed = rows
            .Where(r => !string.IsNullOrWhiteSpace(r.Value))
            .Select(r => new FloorFinishTypeMapEntry(r.Key, r.Value!));
        return new FloorFinishTypeMap(kept.Concat(changed));
    }

    /// <summary>
    /// The type key of a code: its own row, otherwise the default row, otherwise <c>null</c>.
    /// Codes are compared case-insensitively.
    /// </summary>
    /// <param name="code">Finish code.</param>
    public string? Resolve(string? code)
    {
        string wanted = code?.Trim() ?? string.Empty;
        return Entries.LastOrDefault(e => string.Equals(e.Code, wanted, StringComparison.OrdinalIgnoreCase))?.TypeKey
               ?? Entries.LastOrDefault(e => e.Code == DefaultCode)?.TypeKey;
    }
}
