using Plan2BIM.Core.Pipeline;

namespace Plan2BIM.Core.Walls;

/// <summary>
/// Classifies a batch of raw drawing lines with <see cref="LineClassifier"/>.
/// </summary>
public sealed class LineClassificationService
{
    private readonly LineClassifier _classifier;

    /// <summary>Creates the service.</summary>
    /// <param name="classifier">Line classifier; one with the default wall rule when <c>null</c>.</param>
    public LineClassificationService(LineClassifier? classifier = null)
    {
        _classifier = classifier ?? new LineClassifier();
    }

    /// <summary>Classifies every line in the sequence.</summary>
    /// <param name="lines">Raw drawing lines.</param>
    /// <returns>Classified lines in the same order.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="lines"/> is <c>null</c>.</exception>
    public IReadOnlyList<ClassifiedLine> Classify(IEnumerable<PlanLineModel> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        var results = new List<ClassifiedLine>();
        foreach (PlanLineModel line in lines)
            results.Add(_classifier.Classify(line));

        return results;
    }
}
