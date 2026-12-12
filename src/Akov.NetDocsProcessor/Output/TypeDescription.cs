using System.Text.Json.Serialization;
using Akov.NetDocsProcessor.Common;

namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// The type description for classes, interfaces, records, structs, enums and delegates.
/// </summary>
public class TypeDescription : DocumentedElement
{
    /// <summary>
    /// The type kind e.g. `Class`, `Interface`, `Record` etc.
    /// </summary>
    public required ElementType ElementType { get; set; }

    /// <summary>
    /// The metadata name of the type, e.g. <c>Dictionary`2</c>.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The type name with the namespace as it is written in C#,
    /// e.g. <c>System.Collections.Generic.Dictionary&lt;TKey, TValue&gt;</c>.
    /// </summary>
    public required string FullName { get; set; }

    /// <summary>
    /// The full declaration as it is written in C#,
    /// e.g. <c>public abstract class Repository&lt;T&gt; : IRepository&lt;T&gt; where T : class</c>.
    /// </summary>
    public required string Signature { get; set; }

    /// <summary>
    /// The reference to the page info. The display name is the C# name with the containing types.
    /// </summary>
    public required PageInfo Self { get; set; }

    /// <summary>
    /// The reference to the namespace page info.
    /// </summary>
    [BackReference]
    public required PageInfo Namespace { get; set; }

    /// <summary>
    /// The modifiers.
    /// </summary>
    public required PayloadInfo PayloadInfo { get; set; }

    /// <summary>
    /// The base type if it is not Object, ValueType, Enum or a delegate base.
    /// </summary>
    public string? BaseType { get; set; }

    /// <summary>
    /// The implemented interfaces.
    /// </summary>
    public List<string> Interfaces { get; set; } = new();

    /// <summary>
    /// The generic type parameters.
    /// </summary>
    public List<TypeParameterInfo> TypeParameters { get; set; } = new();

    /// <summary>
    /// The parameters of a delegate.
    /// </summary>
    public List<ParameterInfo> Parameters { get; set; } = new();

    /// <summary>
    /// The return type of a delegate.
    /// </summary>
    public string? ReturnType { get; set; }

    /// <summary>
    /// The text of the returns tag of a delegate.
    /// </summary>
    public string? Returns { get; set; }

    /// <summary>
    /// The list of fields.
    /// </summary>
    public List<MemberDescription> Fields { get; } = new();

    /// <summary>
    /// The list of constructors.
    /// </summary>
    public List<MemberDescription> Constructors { get; } = new();

    /// <summary>
    /// The list of properties and indexers.
    /// </summary>
    public List<MemberDescription> Properties { get; } = new();

    /// <summary>
    /// The list of methods.
    /// </summary>
    public List<MemberDescription> Methods { get; } = new();

    /// <summary>
    /// The list of user-defined operators and conversions.
    /// </summary>
    public List<MemberDescription> Operators { get; } = new();

    /// <summary>
    /// The list of events.
    /// </summary>
    public List<MemberDescription> Events { get; } = new();

    /// <summary>
    /// The list of enums members if type is enumeration.
    /// </summary>
    public List<EnumMemberDescription> EnumMembers { get; } = new();

    /// <summary>
    /// All the members except the enum members: fields, constructors, properties, methods, operators and events.
    /// </summary>
    [JsonIgnore]
    public IEnumerable<MemberDescription> Members
        => Fields.Concat(Constructors).Concat(Properties).Concat(Methods).Concat(Operators).Concat(Events);

    /// <summary>Returns the full declaration as it is written in C#.</summary>
    /// <returns>The type declaration.</returns>
    public override string ToString() => Signature;
}
