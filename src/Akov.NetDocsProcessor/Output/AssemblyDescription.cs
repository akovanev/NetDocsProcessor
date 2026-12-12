using System.Text.Json.Serialization;

namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// The description of an assembly: its identity and the namespaces with the visible types.
/// </summary>
public class AssemblyDescription
{
    /// <summary>
    /// The assembly name.
    /// </summary>
    public required string Name { get; set; }

    /// <summary>
    /// The assembly version. The informational version is used when it is declared.
    /// </summary>
    public string? Version { get; set; }

    /// <summary>
    /// The target framework the assembly was built for, e.g. <c>.NETCoreApp,Version=v10.0</c>.
    /// </summary>
    public string? TargetFramework { get; set; }

    /// <summary>
    /// Whether an xml documentation file was found and applied.
    /// </summary>
    public bool HasXmlDocumentation { get; set; }

    /// <summary>
    /// The namespaces ordered by name.
    /// </summary>
    public List<NamespaceDescription> Namespaces { get; } = new();

    /// <summary>
    /// All the types of all the namespaces.
    /// </summary>
    [JsonIgnore]
    public IEnumerable<TypeDescription> Types => Namespaces.SelectMany(n => n.Types);

    /// <summary>
    /// Finds the types by the comment id, the full name, the display name or the simple name.
    /// The generic arguments can be omitted and the case is ignored, so <c>dictionary</c> finds <c>Dictionary&lt;TKey, TValue&gt;</c>.
    /// </summary>
    /// <param name="name">The name to look for.</param>
    /// <returns>The matching types, the exact matches first.</returns>
    public IReadOnlyList<TypeDescription> FindTypes(string name)
    {
        if (string.IsNullOrWhiteSpace(name)) return Array.Empty<TypeDescription>();

        name = name.Trim();
        var exact = Types.Where(t => Matches(t, name, false)).ToList();
        return exact.Count > 0 ? exact : Types.Where(t => Matches(t, name, true)).ToList();
    }

    private static bool Matches(TypeDescription type, string name, bool loose)
    {
        string[] candidates = { type.CommentId, type.FullName, type.Self.DisplayName, type.Name };
        return candidates.Any(candidate =>
            string.Equals(loose ? WithoutGenerics(candidate) : candidate, loose ? WithoutGenerics(name) : name,
                loose ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            || loose && string.Equals(
                WithoutGenerics(type.Self.DisplayName).Split('.')[^1], WithoutGenerics(name), StringComparison.OrdinalIgnoreCase);
    }

    private static string WithoutGenerics(string value)
    {
        var result = new System.Text.StringBuilder();
        int depth = 0;
        for (int i = 0; i < value.Length; i++)
        {
            char c = value[i];
            if (c == '<') depth++;
            else if (c == '>') depth--;
            else if (c == '`')
            {
                while (i + 1 < value.Length && char.IsDigit(value[i + 1])) i++;
            }
            else if (depth == 0) result.Append(c);
        }

        string text = result.ToString();
        return text.StartsWith("T:", StringComparison.Ordinal) ? text[2..] : text;
    }
}
