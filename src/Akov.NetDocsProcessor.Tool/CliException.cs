namespace Akov.NetDocsProcessor.Tool;

/// <summary>
/// An error caused by the input that is reported to the user without a stack trace.
/// </summary>
public class CliException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message for the user.</param>
    public CliException(string message) : base(message)
    {
    }
}
