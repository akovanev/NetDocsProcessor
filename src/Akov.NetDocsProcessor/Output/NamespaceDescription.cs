using System.Text.Json.Serialization;
using Akov.NetDocsProcessor.Common;

namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// The namespace container.
/// </summary>
public class NamespaceDescription
{
    /// <summary>
    /// The namespace name. Empty for the global namespace.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The reference to the page info.
    /// </summary>
    public required PageInfo Self { get; set; }

    /// <summary>
    /// Always <see cref="Common.ElementType.Namespace"/>.
    /// </summary>
    [JsonIgnore]
    public ElementType ElementType => ElementType.Namespace;

    /// <summary>
    /// The list of type descriptions.
    /// </summary>
    public List<TypeDescription> Types { get; } = new();
}
