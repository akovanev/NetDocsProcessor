namespace Akov.NetDocsProcessor.Input;

/// <summary>
/// The set of settings for the documentation output.
/// </summary>
public class GenerationSettings
{
    /// <summary>
    /// Defines which types and members will be removed from the output.
    /// The default value is AccessLevel.Public.
    /// </summary>
    public AccessLevel AccessLevel { get; set; } = AccessLevel.Public;

    /// <summary>
    /// Defines how the text of xml documentation tags is returned.
    /// The default value is DocTextFormat.Markdown.
    /// </summary>
    public DocTextFormat TextFormat { get; set; } = DocTextFormat.Markdown;

    /// <summary>
    /// Additional assemblies, or folders with assemblies, used to resolve the types the assembly depends on.
    /// They are read as metadata only. The assemblies located next to the processed one are always used.
    /// </summary>
    public List<string> ReferencePaths { get; } = new();

    /// <summary>
    /// Whether the assemblies of the current .NET runtime are used to resolve framework types,
    /// so that <c>System.Int32</c> becomes <c>int</c> and <c>Nullable&lt;T&gt;</c> becomes <c>T?</c>.
    /// The default value is true. When false, the types and members are still returned, but the type names
    /// are less readable and the modifiers that depend on the framework, such as <c>readonly struct</c>, are lost.
    /// </summary>
    public bool UseFrameworkReferences { get; set; } = true;
}
