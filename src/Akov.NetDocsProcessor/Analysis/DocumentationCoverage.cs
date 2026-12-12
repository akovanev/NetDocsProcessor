using System.Text;
using Akov.NetDocsProcessor.Common;
using Akov.NetDocsProcessor.Output;

namespace Akov.NetDocsProcessor.Analysis;

/// <summary>
/// An element whose documentation is missing or incomplete.
/// </summary>
public class DocumentationGap
{
    /// <summary>The documentation comment id of the element.</summary>
    public required string CommentId { get; init; }

    /// <summary>The full name of the type the element belongs to. The type itself for the types.</summary>
    public required string Type { get; init; }

    /// <summary>The declaration of the element.</summary>
    public required string Signature { get; init; }

    /// <summary>
    /// What is missing: <c>summary</c>, <c>returns</c>, <c>param:name</c> or <c>typeparam:name</c>.
    /// </summary>
    public required IReadOnlyList<string> Missing { get; init; }
}

/// <summary>
/// The documentation coverage of an assembly.
/// </summary>
public class DocumentationCoverageReport
{
    /// <summary>The assembly name.</summary>
    public required string AssemblyName { get; init; }

    /// <summary>The number of the checked types, members and enum members.</summary>
    public required int Total { get; init; }

    /// <summary>The number of the elements without gaps.</summary>
    public int Documented => Total - Gaps.Count;

    /// <summary>The share of the elements without gaps, from 0 to 100.</summary>
    public double Percent => Total == 0 ? 100 : Math.Round(100.0 * Documented / Total, 1);

    /// <summary>The elements with missing documentation, in the declaration order.</summary>
    public required IReadOnlyList<DocumentationGap> Gaps { get; init; }

    /// <summary>
    /// The number of the elements that inherit the documentation from another assembly with the inheritdoc tag.
    /// Their texts are not in the xml file of the assembly, so they are not checked and not counted in the total.
    /// </summary>
    public int NotChecked { get; init; }

    /// <summary>
    /// Renders the report as Markdown. The list of gaps can be given to a language model to draft the missing comments.
    /// </summary>
    /// <returns>The Markdown text.</returns>
    public string ToMarkdown()
    {
        var builder = new StringBuilder();
        builder.Append("# Documentation coverage: ").Append(AssemblyName).Append("\n\n");
        builder.Append(Documented).Append(" of ").Append(Total).Append(" elements are fully documented (")
            .Append(Percent.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture)).Append("%).\n");

        if (NotChecked > 0)
        {
            builder.Append(NotChecked)
                .Append(" more inherit the documentation from another assembly with inheritdoc and were not checked.\n");
        }

        foreach (var group in Gaps.GroupBy(g => g.Type))
        {
            builder.Append("\n## ").Append(group.Key).Append("\n\n");
            foreach (var gap in group)
                builder.Append("- `").Append(gap.Signature).Append("`: missing ").Append(string.Join(", ", gap.Missing)).Append('\n');
        }

        return builder.ToString();
    }
}

/// <summary>
/// Finds the types and members whose xml documentation is missing or incomplete.
/// </summary>
public static class DocumentationCoverage
{
    /// <summary>
    /// Checks every type, member and enum member of the description for a summary, and the members
    /// for the descriptions of their parameters, type parameters and return values.
    /// Undocumented parameterless constructors are ignored because the compiler can generate them.
    /// </summary>
    /// <param name="assembly">The assembly description.</param>
    /// <returns>The coverage report.</returns>
    public static DocumentationCoverageReport Analyze(AssemblyDescription assembly)
    {
        if (assembly is null) throw new ArgumentNullException(nameof(assembly));

        var gaps = new List<DocumentationGap>();
        int total = 0;
        int notChecked = 0;

        // The source of the documentation is outside of the xml file, so nothing can be said about it.
        bool IsInheritedFromOutside(DocumentedElement element)
        {
            if (!element.HasInheritDoc || element.InheritedDocFrom is not null) return false;

            notChecked++;
            return true;
        }

        void Check(string commentId, string type, string signature, List<string> missing)
        {
            total++;
            if (missing.Count > 0)
                gaps.Add(new DocumentationGap { CommentId = commentId, Type = type, Signature = signature, Missing = missing });
        }

        foreach (var type in assembly.Types)
        {
            if (!IsInheritedFromOutside(type))
            {
                var typeMissing = new List<string>();
                if (type.Summary is null) typeMissing.Add("summary");
                AddMissing(typeMissing, type.TypeParameters, type.Parameters);
                if (type.ElementType == ElementType.Delegate && NeedsReturns(type.ReturnType) && type.Returns is null)
                    typeMissing.Add("returns");
                Check(type.CommentId, type.FullName, type.Signature, typeMissing);
            }

            foreach (var member in type.Members)
            {
                bool isImplicitConstructor = member.MemberType == MemberType.Constructor
                                             && member.Parameters.Count == 0
                                             && member.Summary is null;
                if (isImplicitConstructor || IsInheritedFromOutside(member)) continue;

                var missing = new List<string>();
                if (member.Summary is null) missing.Add("summary");

                AddMissing(missing, member.TypeParameters, member.Parameters);

                if (member.MemberType is MemberType.Method or MemberType.Operator
                    && NeedsReturns(member.ReturnType) && member.Returns is null)
                    missing.Add("returns");

                Check(member.CommentId, type.FullName, member.Signature, missing);
            }

            foreach (var member in type.EnumMembers)
                Check(member.CommentId, type.FullName, $"{type.Self.DisplayName}.{member.Name}",
                    member.Summary is null ? new List<string> { "summary" } : new List<string>());
        }

        return new DocumentationCoverageReport
        {
            AssemblyName = assembly.Name, Total = total, Gaps = gaps, NotChecked = notChecked
        };
    }

    private static void AddMissing(List<string> missing, List<TypeParameterInfo> typeParameters, List<ParameterInfo> parameters)
    {
        missing.AddRange(typeParameters.Where(p => p.Text is null).Select(p => $"typeparam:{p.Name}"));
        missing.AddRange(parameters.Where(p => p.Text is null).Select(p => $"param:{p.Name}"));
    }

    private static bool NeedsReturns(string? returnType)
        => returnType is not (null or "void" or "Task" or "ValueTask");
}
