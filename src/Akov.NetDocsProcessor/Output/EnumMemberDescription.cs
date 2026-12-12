
namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// The description of an enum member.
/// </summary>
public class EnumMemberDescription : DocumentedElement
{
    /// <summary>
    /// The member name.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The constant value of the member.
    /// </summary>
    public string? Value { get; set; }

    /// <summary>
    /// The reference to the enum page info.
    /// </summary>
    [BackReference]
    public required PageInfo Parent { get; set; }

    /// <summary>Returns the member as it is written in C#.</summary>
    /// <returns>The name with the value.</returns>
    public override string ToString() => Value is null ? Name : $"{Name} = {Value}";
}
