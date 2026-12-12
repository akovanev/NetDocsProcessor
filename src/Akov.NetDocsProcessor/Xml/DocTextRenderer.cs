using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Akov.NetDocsProcessor.Input;

namespace Akov.NetDocsProcessor.Xml;

/// <summary>
/// Converts the content of an xml documentation tag to Markdown, plain text or raw xml.
/// </summary>
internal sealed class DocTextRenderer
{
    private const char BlockMarker = '\u0001';

    private readonly DocTextFormat _format;
    private readonly Func<string, string> _referenceName;

    /// <param name="format">The output format.</param>
    /// <param name="referenceName">Returns the name to show for a cref.</param>
    public DocTextRenderer(DocTextFormat format, Func<string, string> referenceName)
    {
        _format = format;
        _referenceName = referenceName;
    }

    private bool IsMarkdown => _format == DocTextFormat.Markdown;

    public string? Render(XElement? element)
    {
        if (element is null) return null;

        if (_format == DocTextFormat.Xml)
        {
            string raw = string.Concat(element.Nodes().Select(n => n.ToString(SaveOptions.DisableFormatting))).Trim();
            return raw.Length == 0 ? null : raw;
        }

        var blocks = new List<string>();
        var builder = new StringBuilder();
        RenderNodes(element.Nodes(), builder, blocks);

        string text = Normalize(builder.ToString());
        // An outer block is always added after the blocks it contains, so the order is reversed.
        for (int index = blocks.Count - 1; index >= 0; index--)
            text = text.Replace($"{BlockMarker}{index}{BlockMarker}", blocks[index]);

        return text.Length == 0 ? null : text;
    }

    /// <summary>The name to show for a cref that is not a part of the processed assembly.</summary>
    public static string GetShortReferenceName(string cref)
    {
        bool hasPrefix = cref.Length > 2 && cref[1] == ':';
        char kind = hasPrefix ? cref[0] : 'T';
        string name = hasPrefix ? cref[2..] : cref;

        int parenthesis = name.IndexOf('(');
        if (parenthesis >= 0) name = name[..parenthesis];

        name = GenericArity().Replace(name, string.Empty).Replace("#ctor", "ctor").Replace('#', '.');
        if (kind == 'N') return name;

        string[] parts = name.Split('.', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return cref;

        return kind is 'T' or '!' || parts.Length == 1 ? parts[^1] : $"{parts[^2]}.{parts[^1]}";
    }

    private void RenderNodes(IEnumerable<XNode> nodes, StringBuilder builder, List<string> blocks)
    {
        foreach (var node in nodes)
        {
            switch (node)
            {
                case XText text:
                    builder.Append(Whitespace().Replace(text.Value, " "));
                    break;
                case XElement element:
                    RenderElement(element, builder, blocks);
                    break;
            }
        }
    }

    private void RenderElement(XElement element, StringBuilder builder, List<string> blocks)
    {
        switch (element.Name.LocalName.ToLowerInvariant())
        {
            case "para":
            case "p":
            case "description":
                builder.Append("\n\n");
                RenderNodes(element.Nodes(), builder, blocks);
                builder.Append("\n\n");
                break;
            case "br":
                builder.Append('\n');
                break;
            case "c":
            case "tt":
                builder.Append(InlineCode(Whitespace().Replace(element.Value, " ").Trim()));
                break;
            case "code":
                builder.Append("\n\n").Append(AddBlock(blocks, CodeBlock(element))).Append("\n\n");
                break;
            case "see":
            case "seealso":
                builder.Append(Reference(element, blocks));
                break;
            case "paramref":
            case "typeparamref":
                builder.Append(InlineCode((string?)element.Attribute("name") ?? string.Empty));
                break;
            case "list":
                builder.Append("\n\n").Append(AddBlock(blocks, List(element, blocks))).Append("\n\n");
                break;
            case "b":
            case "strong":
                builder.Append(Wrap(Inline(element, blocks), "**"));
                break;
            case "i":
            case "em":
                builder.Append(Wrap(Inline(element, blocks), "*"));
                break;
            case "a":
                builder.Append(Link(Inline(element, blocks), (string?)element.Attribute("href")));
                break;
            case "note":
                builder.Append("\n\n").Append(IsMarkdown ? "> " : string.Empty).Append(Inline(element, blocks)).Append("\n\n");
                break;
            default:
                RenderNodes(element.Nodes(), builder, blocks);
                break;
        }
    }

    private string Reference(XElement element, List<string> blocks)
    {
        string content = Inline(element, blocks);

        if ((string?)element.Attribute("cref") is { } cref)
            return content.Length > 0 ? content : InlineCode(_referenceName(cref));

        if ((string?)element.Attribute("langword") is { } langword)
            return InlineCode(langword);

        if ((string?)element.Attribute("href") is { } href)
            return Link(content, href);

        return content;
    }

    private string List(XElement list, List<string> blocks)
    {
        string type = ((string?)list.Attribute("type") ?? "bullet").ToLowerInvariant();
        var items = list.Elements("item").ToList();
        var lines = new List<string>();

        if (type == "table" && IsMarkdown)
        {
            var header = list.Element("listheader");
            string termHeader = header?.Element("term") is { } term ? Inline(term, blocks) : "Term";
            string descriptionHeader = header?.Element("description") is { } description ? Inline(description, blocks) : "Description";
            lines.Add($"| {termHeader} | {descriptionHeader} |");
            lines.Add("| --- | --- |");
            lines.AddRange(items.Select(item =>
                $"| {InlineOrEmpty(item.Element("term"), blocks)} | {InlineOrEmpty(item.Element("description"), blocks)} |"));
            return string.Join("\n", lines);
        }

        for (int index = 0; index < items.Count; index++)
        {
            string prefix = type == "number" ? $"{index + 1}. " : "- ";
            lines.Add(prefix + ListItem(items[index], blocks));
        }

        return string.Join("\n", lines);
    }

    private string ListItem(XElement item, List<string> blocks)
    {
        var term = item.Element("term");
        var description = item.Element("description");

        if (term is not null && description is not null)
            return $"{Wrap(Inline(term, blocks), "**")}: {Inline(description, blocks)}";

        return Inline(description ?? term ?? item, blocks);
    }

    private string InlineOrEmpty(XElement? element, List<string> blocks)
        => element is null ? string.Empty : Inline(element, blocks);

    /// <summary>Renders the content of an element as a single line.</summary>
    private string Inline(XElement element, List<string> blocks)
    {
        var builder = new StringBuilder();
        RenderNodes(element.Nodes(), builder, blocks);
        return Whitespace().Replace(builder.ToString(), " ").Trim();
    }

    private string CodeBlock(XElement element)
    {
        var lines = element.Value.Replace("\r\n", "\n").Split('\n').ToList();
        while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[0])) lines.RemoveAt(0);
        while (lines.Count > 0 && string.IsNullOrWhiteSpace(lines[^1])) lines.RemoveAt(lines.Count - 1);

        int indent = lines
            .Where(l => !string.IsNullOrWhiteSpace(l))
            .Select(l => l.Length - l.TrimStart().Length)
            .DefaultIfEmpty(0)
            .Min();

        var code = lines.Select(l => l.Length >= indent ? l[indent..].TrimEnd() : l.Trim());

        if (!IsMarkdown)
            return string.Join("\n", code.Select(l => l.Length == 0 ? l : $"    {l}"));

        string language = (string?)element.Attribute("lang") ?? (string?)element.Attribute("language") ?? "csharp";
        return $"```{language}\n{string.Join("\n", code)}\n```";
    }

    private string InlineCode(string text)
        => IsMarkdown && text.Length > 0 ? $"`{text}`" : text;

    private string Wrap(string text, string marker)
        => IsMarkdown && text.Length > 0 ? $"{marker}{text}{marker}" : text;

    private string Link(string text, string? href)
    {
        if (string.IsNullOrEmpty(href)) return text;
        if (text.Length == 0 || text == href) return href;
        return IsMarkdown ? $"[{text}]({href})" : $"{text} ({href})";
    }

    private static string AddBlock(List<string> blocks, string block)
    {
        blocks.Add(block);
        return $"{BlockMarker}{blocks.Count - 1}{BlockMarker}";
    }

    private static string Normalize(string text)
    {
        var lines = text.Split('\n').Select(line => Spaces().Replace(line, " ").Trim());
        return BlankLines().Replace(string.Join("\n", lines), "\n\n").Trim();
    }

    // The source generator for the regular expressions does not exist in the older frameworks.
    private static readonly Regex WhitespaceRegex = new(@"\s+", RegexOptions.Compiled);
    private static readonly Regex SpacesRegex = new(@" {2,}", RegexOptions.Compiled);
    private static readonly Regex BlankLinesRegex = new(@"\n{3,}", RegexOptions.Compiled);
    private static readonly Regex GenericArityRegex = new(@"`+\d+", RegexOptions.Compiled);

    private static Regex Whitespace() => WhitespaceRegex;

    private static Regex Spaces() => SpacesRegex;

    private static Regex BlankLines() => BlankLinesRegex;

    private static Regex GenericArity() => GenericArityRegex;
}
