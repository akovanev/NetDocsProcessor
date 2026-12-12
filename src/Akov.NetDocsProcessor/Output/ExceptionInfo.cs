namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// An exception declared with the exception tag.
/// </summary>
public class ExceptionInfo
{
    /// <summary>
    /// The exception type name, e.g. <c>ArgumentNullException</c>.
    /// </summary>
    public string? Type { get; set; }

    /// <summary>
    /// The description when the exception is thrown.
    /// </summary>
    public string? Text { get; set; }

    /// <summary>
    /// The documentation comment id of the exception type, e.g. <c>T:System.ArgumentNullException</c>.
    /// </summary>
    public string? Reference { get; set; }
}
