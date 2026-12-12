namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// An attribute applied to a type or a member.
/// </summary>
public class AttributeInfo
{
    /// <summary>
    /// The attribute name without the Attribute suffix, e.g. <c>Obsolete</c>.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The attribute as it is written in C#, e.g. <c>[Obsolete("Use B instead.")]</c>.
    /// </summary>
    public required string Text { get; set; }

    /// <summary>Returns the attribute as it is written in C#.</summary>
    /// <returns>The attribute text.</returns>
    public override string ToString() => Text;
}
