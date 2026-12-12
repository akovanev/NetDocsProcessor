using System.ComponentModel;
using Akov.NetDocsProcessor.Analysis;
using Akov.NetDocsProcessor.Input;
using ModelContextProtocol.Server;

namespace Akov.NetDocsProcessor.Tool;

/// <summary>
/// The tools exposed by the MCP server.
/// </summary>
[McpServerToolType]
public sealed class NetDocsTools
{
    private const int MaxOutlineLength = 80_000;

    private const string AssemblyDescription =
        "Path to a .dll, or a NuGet package id with an optional version (e.g. 'Newtonsoft.Json' or " +
        "'Newtonsoft.Json@13.0.3') that is already in the local NuGet packages folder.";

    /// <summary>Returns the outline of an assembly.</summary>
    [McpServerTool(Name = "describe_assembly", ReadOnly = true)]
    [Description(
        "Returns the public API of a compiled .NET assembly as a compact C# outline: every type and member " +
        "declaration with a one-line summary from the xml documentation. Use it before writing code against " +
        "a library to see the real signatures instead of guessing them. The assembly is read as metadata only.")]
    public static string DescribeAssembly(
        [Description(AssemblyDescription)] string assembly,
        [Description("Limits the outline to a namespace and its nested namespaces.")] string? @namespace = null,
        [Description("When false only the type declarations are listed, without members. Use it for large assemblies.")]
        bool includeMembers = true)
        => Run(() =>
        {
            var description = ApiQueries.Describe(assembly);
            string outline = ApiQueries.Outline(description, @namespace, includeMembers: includeMembers);
            if (outline.Length <= MaxOutlineLength || !includeMembers) return outline;

            string typesOnly = ApiQueries.Outline(description, @namespace, includeMembers: false);
            if (typesOnly.Length <= MaxOutlineLength)
            {
                return $"// The full outline has {outline.Length} characters, so only the type declarations are listed.\n" +
                       "// Pass a namespace, or call describe_type or search_api to see the members.\n" +
                       typesOnly;
            }

            var namespaces = description.Namespaces
                .Where(n => string.IsNullOrWhiteSpace(@namespace)
                            || n.Name.Equals(@namespace, StringComparison.OrdinalIgnoreCase)
                            || n.Name.StartsWith(@namespace + ".", StringComparison.OrdinalIgnoreCase))
                .Select(n => $"namespace {n.Self.DisplayName} // {n.Types.Count} types");

            return $"// {description.Name} {description.Version} is too large to outline at once " +
                   $"({outline.Length} characters), so only its namespaces are listed.\n" +
                   "// Pass one of them as the namespace, or call search_api.\n" +
                   string.Join("\n", namespaces) + "\n";
        });

    /// <summary>Returns the documentation of a type.</summary>
    [McpServerTool(Name = "describe_type", ReadOnly = true)]
    [Description(
        "Returns the full documentation of one type of a .NET assembly as Markdown: declaration, base types, " +
        "all members with parameters, return values, exceptions, remarks and examples.")]
    public static string DescribeType(
        [Description(AssemblyDescription)] string assembly,
        [Description("The type name: simple or full, the generic arguments can be omitted, the case is ignored.")] string type)
        => Run(() => ApiQueries.TypeDetails(ApiQueries.Describe(assembly), type));

    /// <summary>Searches an assembly.</summary>
    [McpServerTool(Name = "search_api", ReadOnly = true)]
    [Description(
        "Finds the types and members of a .NET assembly whose name, declaration or summary contains the text. " +
        "Returns the matching declarations with their summaries.")]
    public static string SearchApi(
        [Description(AssemblyDescription)] string assembly,
        [Description("The text to look for, the case is ignored.")] string text)
        => Run(() => ApiQueries.Search(ApiQueries.Describe(assembly), text));

    /// <summary>Compares two versions of an assembly.</summary>
    [McpServerTool(Name = "diff_api", ReadOnly = true)]
    [Description(
        "Compares two versions of a .NET assembly and lists the API changes: breaking changes first, then " +
        "deprecations and additions. Use it to plan a package upgrade or to write release notes.")]
    public static string DiffApi(
        [Description("The old version. " + AssemblyDescription)] string oldAssembly,
        [Description("The new version. " + AssemblyDescription)] string newAssembly)
        => Run(() => ApiQueries.Diff(oldAssembly, newAssembly).ToMarkdown());

    /// <summary>Finds the documentation gaps of an assembly.</summary>
    [McpServerTool(Name = "find_documentation_gaps", ReadOnly = true)]
    [Description(
        "Lists the public types and members of a .NET assembly whose xml documentation is missing or incomplete " +
        "(summary, parameters, type parameters, return value) together with the coverage percentage.")]
    public static string FindDocumentationGaps(
        [Description(AssemblyDescription)] string assembly,
        [Description("When true the protected members are checked too.")] bool includeProtected = false)
        => Run(() => DocumentationCoverage
            .Analyze(ApiQueries.Describe(assembly, includeProtected ? AccessLevel.Protected : AccessLevel.Public))
            .ToMarkdown());

    private static string Run(Func<string> action)
    {
        try
        {
            return action();
        }
        catch (CliException e)
        {
            return $"Error: {e.Message}";
        }
    }
}
