namespace Akov.Chillout.Demo.Markdown;

public class Format
{
    public static string H1(string text) => $"# {text}{Environment.NewLine}";
    public static string H2(string text) => $"## {text}{Environment.NewLine}";
    public static string H3(string text) => $"### {text}{Environment.NewLine}";

    public static string? Bold(string? text) => text is null ? null : $"**{text.Trim()}**";
    public static string? Italic(string? text) => text is null ? null : $"*{text}*";

    public static string Code(string text) => text.Length == 0 ? text : $"`{text}`";
    public static string CodeBlock(string code, string language = "csharp")
        => $"```{language}{Environment.NewLine}{code}{Environment.NewLine}```";

    /// <summary>The generic arguments would be read as html tags.</summary>
    public static string Escape(string text) => text.Replace("<", "\\<").Replace(">", "\\>");

    public static string Url(string url, string linkText)
        => $"[{linkText}](./{url.Replace("`", "%60").Replace(" ", "%20")})";
}
