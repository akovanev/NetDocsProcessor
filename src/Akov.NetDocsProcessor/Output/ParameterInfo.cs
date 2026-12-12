namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// A parameter of a method, constructor, indexer or delegate.
/// It is taken from the assembly metadata, so it exists for undocumented members too.
/// </summary>
public class ParameterInfo
{
    /// <summary>
    /// The parameter name.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// The parameter type as it is written in C#, e.g. <c>Dictionary&lt;string, int&gt;?</c>.
    /// </summary>
    public string? Type { get; set; }

    /// <summary>
    /// The parameter modifier: <c>this</c>, <c>ref</c>, <c>out</c>, <c>in</c>, <c>ref readonly</c> or <c>params</c>.
    /// </summary>
    public string? Modifier { get; set; }

    /// <summary>
    /// Whether the parameter has a default value.
    /// </summary>
    public bool IsOptional { get; set; }

    /// <summary>
    /// The default value as a C# literal if the parameter is optional.
    /// </summary>
    public string? DefaultValue { get; set; }

    /// <summary>
    /// The text of the param tag.
    /// </summary>
    public string? Text { get; set; }
}
