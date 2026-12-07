using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using Plan2BIM.Core.Floors;

namespace Plan2BIM.Revit.Floors;

/// <summary>
/// Names of the floor types the import makes: the layers and, in brackets, the type they are made
/// from, so another template gives another type.
/// <code>
/// Slab 150 mm (Generic 300mm)
/// CARPET 20 mm + screed 50 mm (Carpet)
/// Threshold CARPET 20 mm + screed 50 mm (Carpet)
/// </code>
/// </summary>
public static class FloorTypeNaming
{
    /// <summary>Characters Revit does not allow in type names; they become <c>-</c>.</summary>
    private static readonly char[] Invalid = { '\\', ':', '{', '}', '[', ']', '|', ';', '<', '>', '?', '`', '~' };

    /// <summary>The layer part of the name: <c>Slab 150 mm</c> or <c>CARPET 20 mm + screed 50 mm</c>.</summary>
    /// <param name="type">Floor type.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="type"/> is <c>null</c>.</exception>
    public static string LayerName(FloorTypeProperties type)
    {
        ArgumentNullException.ThrowIfNull(type);

        if (type.FillCode is not null)
            return $"Fill {type.FillCode} {Mm(type.TotalThicknessMm)} mm{(type.IsSloped ? " sloped" : string.Empty)}";

        if (type.FinishCode is null)
            return $"Slab {Mm(type.TotalThicknessMm)} mm";

        string name = $"{type.FinishCode} {Mm(type.ThicknessOf(FloorTypeLayerRole.Finish))} mm";
        double screed = type.ThicknessOf(FloorTypeLayerRole.Screed);
        if (screed > 0)
            name = $"{name} + screed {Mm(screed)} mm";
        name = type.IsSloped ? $"{name} sloped" : name;
        return type.IsThreshold ? $"Threshold {name}" : name;
    }

    /// <summary>The full type name: the layer part and the template name in brackets.</summary>
    /// <param name="layerName">Layer part (see <see cref="LayerName"/>).</param>
    /// <param name="templateName">Name of the type it is made from.</param>
    /// <exception cref="System.ArgumentException">A name is empty.</exception>
    public static string Name(string layerName, string templateName)
    {
        if (string.IsNullOrWhiteSpace(layerName))
            throw new ArgumentException("Layer name cannot be empty.", nameof(layerName));
        if (string.IsNullOrWhiteSpace(templateName))
            throw new ArgumentException("Template name cannot be empty.", nameof(templateName));

        var text = new StringBuilder();
        foreach (char c in $"{layerName.Trim()} ({templateName.Trim()})")
            text.Append(Array.IndexOf(Invalid, c) >= 0 ? '-' : c);
        return text.ToString();
    }

    /// <summary>
    /// The templates a floor type name says it was made from, nearest first:
    /// <c>CARPET 20 mm + screed 50 mm (LAMINATE 10 mm (Generic 150mm))</c> gives
    /// <c>LAMINATE 10 mm (Generic 150mm)</c> and <c>Generic 150mm</c>. Empty for a name the import does not make.
    /// </summary>
    /// <param name="typeName">Name of a floor type.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="typeName"/> is <c>null</c>.</exception>
    public static IReadOnlyList<string> TemplateChain(string typeName)
    {
        ArgumentNullException.ThrowIfNull(typeName);

        var chain = new List<string>();
        Match match = MadeByImport.Match(typeName.Trim());
        while (match.Success)
        {
            string template = match.Groups["template"].Value;
            chain.Add(template);
            match = MadeByImport.Match(template);
        }

        return chain;
    }

    /// <summary>A name as <see cref="Name"/> makes it: a layer part as <see cref="LayerName"/> makes it, then the template in brackets.</summary>
    private static readonly Regex MadeByImport = new(
        @"^(?:Slab \d+(?:\.\d)? mm" +
        @"|Fill \S+ \d+(?:\.\d)? mm(?: sloped)?" +
        @"|(?:Threshold )?\S+ \d+(?:\.\d)? mm(?: \+ screed \d+(?:\.\d)? mm)?(?: sloped)?)" +
        @" \((?<template>.+)\)$",
        RegexOptions.CultureInvariant);

    private static string Mm(double value) => Math.Round(value, 1).ToString("0.#", CultureInfo.InvariantCulture);
}
