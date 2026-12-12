namespace Akov.NetDocsProcessor.Input;

/// <summary>
/// Defines how the text of xml documentation tags is returned.
/// </summary>
public enum DocTextFormat
{
    /// <summary>
    /// Markdown: references become inline code, <c>code</c> blocks become fenced blocks, lists become Markdown lists.
    /// </summary>
    Markdown,

    /// <summary>
    /// Plain text without any markup.
    /// </summary>
    PlainText,

    /// <summary>
    /// The raw inner xml of the tag, as it was returned by the versions 1.x.
    /// </summary>
    Xml
}
