using System.Collections;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Akov.NetDocsProcessor.Common;
using Akov.NetDocsProcessor.Output;

namespace Akov.NetDocsProcessor.Rendering;

/// <summary>
/// Renders the assembly description to the formats that are convenient for the language models and the tools around them.
/// </summary>
public static class ApiRenderer
{
    private const string Indent = "    ";

    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions(true);
    private static readonly JsonSerializerOptions CompactJsonOptions = CreateJsonOptions(false);

    /// <summary>
    /// Renders the assembly as a compact C# outline: the declarations of all the types and members
    /// with one-line summaries, without the bodies. It is the cheapest way to tell a language model what an API offers.
    /// </summary>
    /// <param name="assembly">The assembly description.</param>
    /// <param name="options">The outline options.</param>
    /// <returns>The outline text.</returns>
    public static string ToOutline(this AssemblyDescription assembly, OutlineOptions? options = null)
    {
        if (assembly is null) throw new ArgumentNullException(nameof(assembly));
        options ??= new OutlineOptions();

        var builder = new StringBuilder();
        builder.Append("// ").Append(assembly.Name);
        if (assembly.Version is not null) builder.Append(' ').Append(assembly.Version);
        if (assembly.TargetFramework is not null) builder.Append(" (").Append(assembly.TargetFramework).Append(')');
        builder.Append('\n');

        foreach (var @namespace in assembly.Namespaces)
        {
            var types = @namespace.Types.Where(t => options.TypeFilter?.Invoke(t) ?? true).ToList();
            if (types.Count == 0) continue;

            builder.Append('\n');
            bool isGlobal = @namespace.Name.Length == 0;
            if (!isGlobal) builder.Append("namespace ").Append(@namespace.Name).Append("\n{\n");

            for (int index = 0; index < types.Count; index++)
            {
                if (index > 0) builder.Append('\n');
                AppendOutline(builder, types[index], options, isGlobal ? string.Empty : Indent);
            }

            if (!isGlobal) builder.Append("}\n");
        }

        return builder.ToString();
    }

    /// <summary>
    /// Renders a single type as a compact C# outline.
    /// </summary>
    /// <param name="type">The type description.</param>
    /// <param name="options">The outline options.</param>
    /// <returns>The outline text.</returns>
    public static string ToOutline(this TypeDescription type, OutlineOptions? options = null)
    {
        if (type is null) throw new ArgumentNullException(nameof(type));

        var builder = new StringBuilder();
        AppendOutline(builder, type, options ?? new OutlineOptions(), string.Empty);
        return builder.ToString();
    }

    /// <summary>
    /// Renders the whole assembly as Markdown, one section per type with all the documentation details.
    /// </summary>
    /// <param name="assembly">The assembly description.</param>
    /// <returns>The Markdown text.</returns>
    public static string ToMarkdown(this AssemblyDescription assembly)
    {
        if (assembly is null) throw new ArgumentNullException(nameof(assembly));

        var builder = new StringBuilder();
        builder.Append("# ").Append(assembly.Name);
        if (assembly.Version is not null) builder.Append(' ').Append(assembly.Version);
        builder.Append('\n');

        foreach (var type in assembly.Types)
        {
            builder.Append('\n');
            AppendMarkdown(builder, type, 2);
        }

        return CollapseBlankLines(builder.ToString());
    }

    /// <summary>
    /// Renders a single type as Markdown with all the documentation details:
    /// summaries, remarks, examples, parameters, return values and exceptions.
    /// </summary>
    /// <param name="type">The type description.</param>
    /// <returns>The Markdown text.</returns>
    public static string ToMarkdown(this TypeDescription type)
    {
        if (type is null) throw new ArgumentNullException(nameof(type));

        var builder = new StringBuilder();
        AppendMarkdown(builder, type, 1);
        return CollapseBlankLines(builder.ToString());
    }

    /// <summary>
    /// Serializes the assembly description to JSON. Empty lists, nulls and false flags are omitted.
    /// </summary>
    /// <param name="assembly">The assembly description.</param>
    /// <param name="indented">Whether the JSON is indented.</param>
    /// <returns>The JSON text.</returns>
    public static string ToJson(this AssemblyDescription assembly, bool indented = true)
        => JsonSerializer.Serialize(assembly, indented ? JsonOptions : CompactJsonOptions);

    /// <summary>
    /// Serializes a type description to JSON. Empty lists, nulls and false flags are omitted.
    /// </summary>
    /// <param name="type">The type description.</param>
    /// <param name="indented">Whether the JSON is indented.</param>
    /// <returns>The JSON text.</returns>
    public static string ToJson(this TypeDescription type, bool indented = true)
        => JsonSerializer.Serialize(type, indented ? JsonOptions : CompactJsonOptions);

    private static void AppendOutline(StringBuilder builder, TypeDescription type, OutlineOptions options, string indent)
    {
        AppendOutlineHeader(builder, type, options, indent);
        builder.Append(indent).Append(type.Signature);

        if (type.ElementType == ElementType.Delegate)
        {
            builder.Append(";\n");
            return;
        }

        if (!options.IncludeMembers)
        {
            builder.Append(";\n");
            return;
        }

        string memberIndent = indent + Indent;

        if (type.ElementType == ElementType.Enum)
        {
            bool isDocumented = options.IncludeSummaries && type.EnumMembers.Any(m => m.Summary is not null || m.IsObsolete);
            if (!isDocumented)
            {
                builder.Append(" { ").Append(string.Join(", ", type.EnumMembers)).Append(" }\n");
                return;
            }

            builder.Append('\n').Append(indent).Append("{\n");
            foreach (var member in type.EnumMembers)
            {
                AppendOutlineHeader(builder, member, options, memberIndent);
                builder.Append(memberIndent).Append(member).Append(",\n");
            }

            builder.Append(indent).Append("}\n");
            return;
        }

        var members = type.Members.ToList();
        if (members.Count == 0)
        {
            builder.Append(" { }\n");
            return;
        }

        builder.Append('\n').Append(indent).Append("{\n");
        foreach (var member in members)
        {
            AppendOutlineHeader(builder, member, options, memberIndent);
            builder.Append(memberIndent).Append(member.Signature);
            if (member.MemberType != MemberType.Property) builder.Append(';');
            builder.Append('\n');
        }

        builder.Append(indent).Append("}\n");
    }

    private static void AppendOutlineHeader(StringBuilder builder, DocumentedElement element, OutlineOptions options, string indent)
    {
        if (options.IncludeSummaries && ToSingleLine(element.Summary, options.MaxSummaryLength) is { } summary)
            builder.Append(indent).Append("/// ").Append(summary).Append('\n');

        if (element.IsObsolete)
        {
            builder.Append(indent).Append(element.ObsoleteMessage is null
                ? "[Obsolete]"
                : $"[Obsolete(\"{element.ObsoleteMessage.Replace("\"", "\\\"")}\")]").Append('\n');
        }
    }

    private static void AppendMarkdown(StringBuilder builder, TypeDescription type, int level)
    {
        string heading = new('#', level);
        string subHeading = new('#', level + 1);

        builder.Append(heading).Append(' ').Append(type.Self.DisplayName)
            .Append(" (").Append(type.ElementType.ToString().ToLowerInvariant()).Append(")\n\n");

        builder.Append("Namespace: `").Append(type.Namespace.DisplayName).Append("`\n\n");
        builder.Append("```csharp\n");
        foreach (var attribute in type.Attributes) builder.Append(attribute.Text).Append('\n');
        builder.Append(type.Signature).Append("\n```\n");

        AppendParagraph(builder, type.Summary);
        AppendObsolete(builder, type, string.Empty);
        AppendLabeled(builder, "Remarks", type.Remarks, string.Empty);
        AppendLabeled(builder, "Example", type.Example, string.Empty);

        var details = new List<string>();
        details.AddRange(type.TypeParameters.Where(p => p.Text is not null).Select(p => $"- `{p.Name}`: {p.Text}"));
        details.AddRange(type.Parameters.Where(p => p.Text is not null).Select(p => $"- `{p.Name}`: {p.Text}"));
        if (type.Returns is not null) details.Add($"- Returns: {type.Returns}");
        details.AddRange(type.SeeAlso.Select(s => $"- See also: {FormatReference(s)}"));
        if (details.Count > 0) builder.Append('\n').Append(string.Join("\n", details)).Append('\n');

        if (type.EnumMembers.Count > 0)
        {
            builder.Append('\n').Append(subHeading).Append(" Members\n\n");
            foreach (var member in type.EnumMembers)
            {
                builder.Append("- `").Append(member).Append('`');
                if (member.Summary is not null) builder.Append(": ").Append(ToSingleLine(member.Summary, int.MaxValue));
                if (member.IsObsolete) builder.Append(" *(obsolete)*");
                builder.Append('\n');
            }
        }

        AppendMarkdownMembers(builder, subHeading, "Fields", type.Fields);
        AppendMarkdownMembers(builder, subHeading, "Constructors", type.Constructors);
        AppendMarkdownMembers(builder, subHeading, "Properties", type.Properties);
        AppendMarkdownMembers(builder, subHeading, "Methods", type.Methods);
        AppendMarkdownMembers(builder, subHeading, "Operators", type.Operators);
        AppendMarkdownMembers(builder, subHeading, "Events", type.Events);
    }

    private static void AppendMarkdownMembers(StringBuilder builder, string heading, string title, List<MemberDescription> members)
    {
        if (members.Count == 0) return;

        builder.Append('\n').Append(heading).Append(' ').Append(title).Append("\n\n");

        foreach (var member in members)
        {
            builder.Append("- `").Append(member.Signature).Append('`');
            if (ToSingleLine(FirstParagraph(member.Summary), int.MaxValue) is { } summary)
                builder.Append(": ").Append(summary);
            builder.Append('\n');

            string indent = "  ";
            string? rest = RestParagraphs(member.Summary);
            if (rest is not null) builder.Append('\n').Append(IndentText(rest, indent)).Append("\n\n");

            AppendObsolete(builder, member, indent);

            foreach (var typeParameter in member.TypeParameters.Where(p => p.Text is not null))
                builder.Append(indent).Append("- `").Append(typeParameter.Name).Append("`: ").Append(Inline(typeParameter.Text)).Append('\n');

            foreach (var parameter in member.Parameters.Where(p => p.Text is not null))
                builder.Append(indent).Append("- `").Append(parameter.Name).Append("`: ").Append(Inline(parameter.Text)).Append('\n');

            if (member.Returns is not null)
                builder.Append(indent).Append("- Returns: ").Append(Inline(member.Returns)).Append('\n');

            if (member.Value is not null)
                builder.Append(indent).Append("- Value: ").Append(Inline(member.Value)).Append('\n');

            foreach (var exception in member.Exceptions)
            {
                builder.Append(indent).Append("- Throws `").Append(exception.Type ?? exception.Reference ?? "exception").Append('`');
                if (exception.Text is not null) builder.Append(": ").Append(Inline(exception.Text));
                builder.Append('\n');
            }

            foreach (var attribute in member.Attributes.Where(a => a.Name != "Obsolete"))
                builder.Append(indent).Append("- Attribute: `").Append(attribute.Text).Append("`\n");

            foreach (var reference in member.SeeAlso)
                builder.Append(indent).Append("- See also: ").Append(FormatReference(reference)).Append('\n');

            AppendLabeled(builder, "Remarks", member.Remarks, indent);
            AppendLabeled(builder, "Example", member.Example, indent);
        }
    }

    private static void AppendParagraph(StringBuilder builder, string? text)
    {
        if (text is not null) builder.Append('\n').Append(text).Append('\n');
    }

    private static void AppendObsolete(StringBuilder builder, DocumentedElement element, string indent)
    {
        if (!element.IsObsolete) return;

        if (indent.Length == 0) builder.Append('\n');
        builder.Append(indent).Append(indent.Length == 0 ? string.Empty : "- ").Append("**Obsolete**");
        if (element.ObsoleteMessage is not null) builder.Append(": ").Append(element.ObsoleteMessage);
        builder.Append('\n');
    }

    private static void AppendLabeled(StringBuilder builder, string label, string? text, string indent)
    {
        if (text is null) return;

        if (indent.Length == 0)
        {
            builder.Append("\n**").Append(label).Append(":** ").Append(text).Append('\n');
            return;
        }

        // The text can contain code blocks, so it is kept as a block inside the list item.
        builder.Append('\n').Append(indent).Append("**").Append(label).Append(":**\n\n")
            .Append(IndentText(text, indent)).Append("\n\n");
    }

    private static string FormatReference(ReferenceInfo reference)
        => reference.CommentId is null && reference.Url is not null && reference.Url != reference.DisplayName
            ? $"[{reference.DisplayName}]({reference.Url})"
            : reference.CommentId is not null ? $"`{reference.DisplayName}`" : reference.DisplayName;

    private static string CollapseBlankLines(string text)
    {
        while (text.Contains("\n\n\n", StringComparison.Ordinal))
            text = text.Replace("\n\n\n", "\n\n");

        return text.TrimEnd('\n') + "\n";
    }

    private static string IndentText(string text, string indent)
        => string.Join("\n", text.Split('\n').Select(line => line.Length == 0 ? line : indent + line));

    private static string Inline(string? text) => ToSingleLine(text, int.MaxValue) ?? string.Empty;

    private static string? FirstParagraph(string? text)
    {
        if (text is null) return null;
        int index = text.IndexOf("\n\n", StringComparison.Ordinal);
        return index < 0 ? text : text[..index];
    }

    private static string? RestParagraphs(string? text)
    {
        if (text is null) return null;
        int index = text.IndexOf("\n\n", StringComparison.Ordinal);
        return index < 0 ? null : text[(index + 2)..].Trim();
    }

    private static string? ToSingleLine(string? text, int maxLength)
    {
        string? paragraph = maxLength == int.MaxValue ? text : FirstParagraph(text);
        if (string.IsNullOrWhiteSpace(paragraph)) return null;

        string line = string.Join(' ', paragraph.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return line.Length <= maxLength || maxLength < 2 ? line : line[..(maxLength - 1)].TrimEnd() + "…";
    }

    private static JsonSerializerOptions CreateJsonOptions(bool indented)
        => new()
        {
            WriteIndented = indented,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            Converters = { new JsonStringEnumConverter() },
            TypeInfoResolver = new DefaultJsonTypeInfoResolver { Modifiers = { SkipEmptyValues } }
        };

    private static void SkipEmptyValues(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Kind != JsonTypeInfoKind.Object) return;

        foreach (var property in typeInfo.Properties)
        {
            // The model is only written, so the required members do not have to be checked.
            property.IsRequired = false;

            if (property.AttributeProvider?.IsDefined(typeof(BackReferenceAttribute), false) == true)
                property.ShouldSerialize = (_, _) => false;
            else if (property.PropertyType == typeof(bool) || property.PropertyType == typeof(bool?))
                property.ShouldSerialize = (_, value) => value is true;
            else if (property.PropertyType != typeof(string) && typeof(IEnumerable).IsAssignableFrom(property.PropertyType))
                property.ShouldSerialize = (_, value) => value is ICollection { Count: > 0 };
        }
    }
}
