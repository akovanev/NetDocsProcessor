using Akov.NetDocsProcessor.Common;

namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// The member description for constructors, fields, properties, methods, events and operators.
/// </summary>
public class MemberDescription : DocumentedElement
{
    /// <summary>
    /// The member kind.
    /// </summary>
    public required MemberType MemberType { get; set; }

    /// <summary>
    /// The member name as it is written in C#. The type name for constructors.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The full declaration as it is written in C#,
    /// e.g. <c>public string GetGreeting(string name, int count = 1)</c>.
    /// </summary>
    public required string Signature { get; set; }

    /// <summary>
    /// The reference to the page info. The display name contains the parameters.
    /// </summary>
    public required PageInfo Self { get; set; }

    /// <summary>
    /// The reference to the parent page info. This can be a class, struct, record or interface.
    /// </summary>
    [BackReference]
    public required PageInfo Parent { get; set; }

    /// <summary>
    /// The modifiers.
    /// </summary>
    public required PayloadInfo PayloadInfo { get; set; }

    /// <summary>
    /// The type of a field, property or event, or the return type of a method. Null for constructors.
    /// </summary>
    public string? ReturnType { get; set; }

    /// <summary>
    /// The generic type parameters of a method.
    /// </summary>
    public List<TypeParameterInfo> TypeParameters { get; set; } = new();

    /// <summary>
    /// The parameters of a constructor, method, operator or indexer.
    /// </summary>
    public List<ParameterInfo> Parameters { get; set; } = new();

    /// <summary>
    /// The text of the returns tag.
    /// </summary>
    public string? Returns { get; set; }

    /// <summary>
    /// The text of the value tag.
    /// </summary>
    public string? Value { get; set; }

    /// <summary>
    /// The declared exceptions.
    /// </summary>
    public List<ExceptionInfo> Exceptions { get; set; } = new();

    /// <summary>Returns the full declaration as it is written in C#.</summary>
    /// <returns>The member declaration.</returns>
    public override string ToString() => Signature;
}
