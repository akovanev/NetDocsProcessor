namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// The base for everything that can carry an xml documentation comment: types, members and enum members.
/// </summary>
public abstract class DocumentedElement
{
    /// <summary>
    /// The documentation comment id, e.g. <c>M:Namespace.Type.Method(System.String)</c>.
    /// It is the stable key of the element.
    /// </summary>
    public required string CommentId { get; set; }

    /// <summary>
    /// The text of the summary tag.
    /// </summary>
    public string? Summary { get; set; }

    /// <summary>
    /// The text of the remarks tag.
    /// </summary>
    public string? Remarks { get; set; }

    /// <summary>
    /// The text of the example tag.
    /// </summary>
    public string? Example { get; set; }

    /// <summary>
    /// The related references declared with the top level seealso tags.
    /// </summary>
    public List<ReferenceInfo> SeeAlso { get; set; } = new();

    /// <summary>
    /// The attributes applied to the element. Compiler-only attributes are skipped.
    /// </summary>
    public List<AttributeInfo> Attributes { get; set; } = new();

    /// <summary>
    /// Whether the element is marked with the Obsolete attribute.
    /// </summary>
    public bool IsObsolete { get; set; }

    /// <summary>
    /// The message of the Obsolete attribute if any.
    /// </summary>
    public string? ObsoleteMessage { get; set; }

    /// <summary>
    /// Whether the comment of the element has the inheritdoc tag.
    /// </summary>
    public bool HasInheritDoc { get; set; }

    /// <summary>
    /// The comment id of the element the documentation was inherited from with the inheritdoc tag.
    /// Null when there is no such tag, or when the source is not in the xml file of the assembly,
    /// for example when it belongs to the framework.
    /// </summary>
    public string? InheritedDocFrom { get; set; }

    /// <summary>
    /// The declaration without the annotations of the nullable reference types.
    /// Two versions of an element with the same value are compatible at run time.
    /// </summary>
    internal string? CompatibilitySignature { get; set; }
}
