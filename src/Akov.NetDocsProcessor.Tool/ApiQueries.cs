using System.Collections.Concurrent;
using System.Text;
using Akov.NetDocsProcessor.Analysis;
using Akov.NetDocsProcessor.Api;
using Akov.NetDocsProcessor.Input;
using Akov.NetDocsProcessor.Output;
using Akov.NetDocsProcessor.Rendering;

namespace Akov.NetDocsProcessor.Tool;

/// <summary>
/// The operations shared by the command line and the MCP server.
/// </summary>
public static class ApiQueries
{
    private const int MaxSearchResults = 50;

    private static readonly ConcurrentDictionary<string, AssemblyDescription> Cache = new();

    /// <summary>
    /// Describes an assembly. The result is cached until the files change.
    /// </summary>
    /// <param name="assembly">A path to a dll or a NuGet package id with an optional version.</param>
    /// <param name="accessLevel">The access level.</param>
    /// <param name="xmlPath">The path to the xml documentation file, when it is not next to the dll.</param>
    /// <param name="references">Additional assemblies or folders used to resolve the dependencies.</param>
    /// <returns>The assembly description.</returns>
    public static AssemblyDescription Describe(
        string assembly,
        AccessLevel accessLevel = AccessLevel.Public,
        string? xmlPath = null,
        IEnumerable<string>? references = null)
        => Describe(AssemblyLocator.Resolve(assembly, xmlPath), accessLevel, references);

    private static AssemblyDescription Describe(AssemblyPaths paths, AccessLevel accessLevel, IEnumerable<string>? references)
    {
        var referenceList = references?.ToList() ?? new List<string>();

        string key = string.Join('|',
            paths.DllPath, File.GetLastWriteTimeUtc(paths.DllPath).Ticks,
            paths.XmlPath, paths.XmlPath is null ? 0 : File.GetLastWriteTimeUtc(paths.XmlPath).Ticks,
            accessLevel, string.Join(';', referenceList));

        return Cache.GetOrAdd(key, _ =>
        {
            var settings = new GenerationSettings { AccessLevel = accessLevel };
            settings.ReferencePaths.AddRange(referenceList);

            try
            {
                return new DocsProcessorApi().Describe(paths, settings);
            }
            catch (Exception e) when (e is InvalidOperationException or FileNotFoundException)
            {
                throw new CliException(e.Message);
            }
        });
    }

    /// <summary>
    /// Renders the compact C# outline of an assembly, optionally limited to a namespace or a type.
    /// </summary>
    /// <param name="description">The assembly description.</param>
    /// <param name="namespace">The namespace to show. The nested namespaces are included.</param>
    /// <param name="type">The type to show.</param>
    /// <param name="includeMembers">Whether the members are listed.</param>
    /// <param name="includeSummaries">Whether the summaries are written.</param>
    /// <returns>The outline text.</returns>
    public static string Outline(
        AssemblyDescription description,
        string? @namespace = null,
        string? type = null,
        bool includeMembers = true,
        bool includeSummaries = true)
    {
        var options = new OutlineOptions { IncludeMembers = includeMembers, IncludeSummaries = includeSummaries };

        if (!string.IsNullOrWhiteSpace(type))
        {
            var selected = FindTypes(description, type).ToHashSet();
            options.TypeFilter = selected.Contains;
        }
        else if (!string.IsNullOrWhiteSpace(@namespace))
        {
            var selected = description.Namespaces
                .Where(n => n.Name.Equals(@namespace, StringComparison.OrdinalIgnoreCase)
                            || n.Name.StartsWith(@namespace + ".", StringComparison.OrdinalIgnoreCase))
                .SelectMany(n => n.Types)
                .ToHashSet();

            if (selected.Count == 0)
                throw new CliException(
                    $"The namespace {@namespace} was not found. Available: {string.Join(", ", description.Namespaces.Select(n => n.Self.DisplayName))}.");

            options.TypeFilter = selected.Contains;
        }

        return description.ToOutline(options);
    }

    /// <summary>
    /// Renders the full documentation of the types with the given name as Markdown.
    /// </summary>
    /// <param name="description">The assembly description.</param>
    /// <param name="type">The type name: simple, full, with or without the generic arguments.</param>
    /// <returns>The Markdown text.</returns>
    public static string TypeDetails(AssemblyDescription description, string type)
        => string.Join("\n", FindTypes(description, type).Select(t => t.ToMarkdown()));

    /// <summary>
    /// Finds the types and members whose name, declaration or summary contains the text.
    /// </summary>
    /// <param name="description">The assembly description.</param>
    /// <param name="text">The text to look for, the case is ignored.</param>
    /// <returns>The list of the matching declarations with the summaries.</returns>
    public static string Search(AssemblyDescription description, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new CliException("The search text is empty.");

        bool Matches(string? value) => value?.Contains(text, StringComparison.OrdinalIgnoreCase) == true;

        var results = new List<string>();
        foreach (var type in description.Types)
        {
            if (Matches(type.Signature) || Matches(type.Summary))
                results.Add(Format(type.FullName, type.Signature, type.Summary));

            foreach (var member in type.Members)
            {
                if (Matches(member.Signature) || Matches(member.Summary))
                    results.Add(Format(type.FullName, member.Signature, member.Summary));
            }

            foreach (var member in type.EnumMembers)
            {
                if (Matches(member.Name) || Matches(member.Summary))
                    results.Add(Format(type.FullName, member.ToString(), member.Summary));
            }
        }

        if (results.Count == 0) return $"Nothing in {description.Name} matches '{text}'.\n";

        var builder = new StringBuilder();
        builder.Append(results.Count).Append(" match(es) for '").Append(text).Append("' in ").Append(description.Name);
        if (results.Count > MaxSearchResults) builder.Append(", the first ").Append(MaxSearchResults).Append(" are shown");
        builder.Append(":\n\n");

        foreach (string result in results.Take(MaxSearchResults))
            builder.Append(result).Append('\n');

        return builder.ToString();
    }

    /// <summary>
    /// Compares two versions of an assembly.
    /// </summary>
    /// <param name="oldAssembly">The old version: a path to a dll or a package id with a version.</param>
    /// <param name="newAssembly">The new version: a path to a dll or a package id with a version.</param>
    /// <param name="accessLevel">The access level, Protected by default: everything a consumer can use or override.</param>
    /// <param name="references">Additional assemblies or folders used to resolve the dependencies.</param>
    /// <returns>The comparison result.</returns>
    public static ApiDiffResult Diff(
        string oldAssembly,
        string newAssembly,
        AccessLevel accessLevel = AccessLevel.Protected,
        IEnumerable<string>? references = null)
    {
        var (oldPaths, newPaths) = AssemblyLocator.ResolvePair(oldAssembly, newAssembly);
        var referenceList = references?.ToList();
        return ApiDiff.Compare(Describe(oldPaths, accessLevel, referenceList), Describe(newPaths, accessLevel, referenceList));
    }

    private static IReadOnlyList<TypeDescription> FindTypes(AssemblyDescription description, string type)
    {
        var types = description.FindTypes(type);
        if (types.Count > 0) return types;

        var similar = description.Types
            .Where(t => t.FullName.Contains(type, StringComparison.OrdinalIgnoreCase))
            .Select(t => t.FullName)
            .Take(10)
            .ToList();

        throw new CliException(similar.Count > 0
            ? $"The type {type} was not found in {description.Name}. Similar: {string.Join(", ", similar)}."
            : $"The type {type} was not found in {description.Name}.");
    }

    private static string Format(string type, string signature, string? summary)
    {
        string line = $"- {type}: `{signature}`";
        if (summary is null) return line;

        string text = string.Join(' ', summary.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return $"{line} — {(text.Length > 160 ? text[..159] + "…" : text)}";
    }
}
