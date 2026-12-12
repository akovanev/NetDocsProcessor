using Akov.NetDocsProcessor.Output;

namespace Akov.NetDocsProcessor.Rendering;

/// <summary>
/// The options for the compact C# outline.
/// </summary>
public class OutlineOptions
{
    /// <summary>
    /// Whether the summaries are written as one-line comments above the declarations.
    /// The default value is true.
    /// </summary>
    public bool IncludeSummaries { get; set; } = true;

    /// <summary>
    /// The maximum length of a summary. A longer summary is cut. The default value is 160.
    /// </summary>
    public int MaxSummaryLength { get; set; } = 160;

    /// <summary>
    /// Whether the members are written. When false only the type declarations are listed.
    /// The default value is true.
    /// </summary>
    public bool IncludeMembers { get; set; } = true;

    /// <summary>
    /// Selects the types to write. All the types are written by default.
    /// </summary>
    public Func<TypeDescription, bool>? TypeFilter { get; set; }
}
