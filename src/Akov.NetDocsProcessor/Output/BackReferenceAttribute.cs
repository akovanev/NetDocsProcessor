namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// Marks a property that points back to the container of the element.
/// Such properties are not written to JSON by <see cref="Rendering.ApiRenderer"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class BackReferenceAttribute : Attribute
{
}
