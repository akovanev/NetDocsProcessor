namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// A reference to another element or to an external resource.
/// </summary>
public class ReferenceInfo
{
    /// <summary>
    /// The text to show for the reference.
    /// </summary>
    public required string DisplayName { get; set; }

    /// <summary>
    /// The documentation comment id of the referenced element, if the reference is a cref.
    /// </summary>
    public string? CommentId { get; set; }

    /// <summary>
    /// The relative page url when the referenced element belongs to the same assembly,
    /// or the external link when the reference is a href.
    /// </summary>
    public string? Url { get; set; }
}
