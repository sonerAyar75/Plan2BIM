using Plan2BIM.Core.Drawings;

namespace Plan2BIM.Core.Pipeline;

/// <summary>
/// A drawing and its analysis: the input of the import modules. Walls, columns and openings are
/// analysed together by <see cref="CenterLinePipeline"/> (they depend on each other: openings
/// bridge wall gaps and are attached to wall footprints, columns close wall gaps), so their modules
/// read <see cref="Analysis"/>. A module for another kind of element reads its entities from
/// <see cref="Plan"/> with its own reader and layer rule, without changing the analysis.
/// </summary>
public sealed class AnalyzedDrawing
{
    /// <summary>Creates the drawing.</summary>
    /// <param name="path">Path of the drawing file.</param>
    /// <param name="plan">The drawing as analysed: placed, the user's layers read as Plan2BIM layers.</param>
    /// <param name="analysis">Analysis of the walls, columns and openings.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public AnalyzedDrawing(string path, PlanDrawing plan, CenterLinePipeline.Result analysis)
    {
        Path = path ?? throw new ArgumentNullException(nameof(path));
        Plan = plan ?? throw new ArgumentNullException(nameof(plan));
        Analysis = analysis ?? throw new ArgumentNullException(nameof(analysis));
    }

    /// <summary>Path of the drawing file.</summary>
    public string Path { get; }

    /// <summary>The drawing as analysed, for modules that read their own entities.</summary>
    public PlanDrawing Plan { get; }

    /// <summary>Analysis of the walls, columns and openings.</summary>
    public CenterLinePipeline.Result Analysis { get; }
}
