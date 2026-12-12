namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// A generic type parameter of a type or a method.
/// </summary>
public class TypeParameterInfo
{
    /// <summary>
    /// The type parameter name.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    /// The constraints as they are written in C# after the colon, e.g. <c>class, IDisposable, new()</c>.
    /// </summary>
    public string? Constraints { get; set; }

    /// <summary>
    /// The text of the typeparam tag.
    /// </summary>
    public string? Text { get; set; }
}
