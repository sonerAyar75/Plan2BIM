using System.Text;

namespace Plan2BIM.Core.Layers;

/// <summary>
/// Reads and writes the layer map as a text file, so an office can keep its layer standard:
/// one rule per line, <c>Layer;ReadAs</c> (semicolon or tab); <c>#</c> starts a comment.
/// </summary>
public static class LayerMapFile
{
    /// <summary>Header line of the file.</summary>
    public const string Header = "Layer;ReadAs";

    /// <summary>Reads a file.</summary>
    /// <param name="path">File path.</param>
    /// <param name="errors">Lines that could not be read, with the reason.</param>
    /// <returns>The rules that could be read.</returns>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    public static LayerMap Read(string path, out IReadOnlyList<string> errors)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!File.Exists(path))
            throw new FileNotFoundException("Layer map file was not found.", path);

        using var reader = new StreamReader(path, detectEncodingFromByteOrderMarks: true);
        return Parse(reader, out errors);
    }

    /// <summary>Reads rules from text.</summary>
    /// <param name="reader">Text to read.</param>
    /// <param name="errors">Lines that could not be read, with the reason.</param>
    /// <returns>The rules that could be read.</returns>
    public static LayerMap Parse(TextReader reader, out IReadOnlyList<string> errors)
    {
        ArgumentNullException.ThrowIfNull(reader);

        var rules = new List<LayerMapRule>();
        var problems = new List<string>();
        int lineNumber = 0;
        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            lineNumber++;
            string trimmed = line.Trim();
            if (trimmed.Length == 0 || trimmed.StartsWith('#') || trimmed.Equals(Header, StringComparison.OrdinalIgnoreCase))
                continue;

            string[] fields = trimmed.Split(new[] { ';', '\t' });
            if (fields.Length != 2)
            {
                problems.Add($"Line {lineNumber}: expected 2 fields ({Header}), found {fields.Length}.");
                continue;
            }

            if (LayerMapRule.TryCreate(fields[0], fields[1], out LayerMapRule? rule, out string? error))
                rules.Add(rule!);
            else
                problems.Add($"Line {lineNumber}: {error}");
        }

        errors = problems;
        return new LayerMap(rules);
    }

    /// <summary>Writes the rules to a file (UTF-8).</summary>
    /// <param name="path">File path; its folder is created when missing.</param>
    /// <param name="map">Rules to write.</param>
    public static void Write(string path, LayerMap map)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(map);

        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        var lines = new List<string>
        {
            "# Plan2BIM layer map: a layer of the drawing -> the Plan2BIM layer it is read as.",
            "# * stands for any text, {n} for a number the target may repeat (A-WALL-{n};WALL-{n}).",
            $"# {LayerMapRule.NotReadTarget} as the target leaves a layer out on purpose (A-TEXT;{LayerMapRule.NotReadTarget}).",
            Header
        };
        lines.AddRange(map.Rules.Select(r => $"{r.Pattern};{r.Target}"));
        File.WriteAllLines(path, lines, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }
}
