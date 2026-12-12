using System.Text;
using Akov.NetDocsProcessor.Common;
using Akov.NetDocsProcessor.Output;

namespace Akov.NetDocsProcessor.Analysis;

/// <summary>
/// The kind of a change between two versions of an API.
/// </summary>
public enum ApiChangeKind
{
    /// <summary>The element exists only in the new version.</summary>
    Added,

    /// <summary>The element exists only in the old version.</summary>
    Removed,

    /// <summary>The element exists in both versions with different declarations.</summary>
    Changed,

    /// <summary>The element became obsolete in the new version.</summary>
    Deprecated
}

/// <summary>
/// A single change between two versions of an API.
/// </summary>
public class ApiChange
{
    /// <summary>The kind of the change.</summary>
    public required ApiChangeKind Kind { get; init; }

    /// <summary>Whether the code compiled against the old version can stop compiling or working.</summary>
    public required bool IsBreaking { get; init; }

    /// <summary>The documentation comment id of the changed element.</summary>
    public required string CommentId { get; init; }

    /// <summary>The full name of the type the element belongs to. The type itself for the type changes.</summary>
    public required string Type { get; init; }

    /// <summary>The declaration in the old version, null for the added elements.</summary>
    public string? OldSignature { get; init; }

    /// <summary>The declaration in the new version, null for the removed elements.</summary>
    public string? NewSignature { get; init; }

    /// <summary>The explanation of the change.</summary>
    public required string Description { get; init; }
}

/// <summary>
/// The result of the comparison of two versions of an API.
/// </summary>
public class ApiDiffResult
{
    /// <summary>The name of the old assembly.</summary>
    public required string OldName { get; init; }

    /// <summary>The version of the old assembly.</summary>
    public string? OldVersion { get; init; }

    /// <summary>The name of the new assembly.</summary>
    public required string NewName { get; init; }

    /// <summary>The version of the new assembly.</summary>
    public string? NewVersion { get; init; }

    /// <summary>The target framework the old assembly was built for.</summary>
    public string? OldTargetFramework { get; init; }

    /// <summary>The target framework the new assembly was built for.</summary>
    public string? NewTargetFramework { get; init; }

    /// <summary>All the changes, the breaking ones first.</summary>
    public required IReadOnlyList<ApiChange> Changes { get; init; }

    /// <summary>The changes that can break the code compiled against the old version.</summary>
    public IEnumerable<ApiChange> BreakingChanges => Changes.Where(c => c.IsBreaking);

    /// <summary>Whether there is at least one breaking change.</summary>
    public bool HasBreakingChanges => Changes.Any(c => c.IsBreaking);

    /// <summary>
    /// Renders the result as Markdown: breaking changes, deprecations and additions.
    /// It can be used as release notes or as the input of a migration prompt.
    /// </summary>
    /// <returns>The Markdown text.</returns>
    public string ToMarkdown()
    {
        var builder = new StringBuilder();
        builder.Append("# API changes: ").Append(OldName).Append(' ').Append(OldVersion)
            .Append(" → ").Append(NewName).Append(' ').Append(NewVersion).Append("\n\n");

        if (OldTargetFramework != NewTargetFramework)
        {
            builder.Append("> The versions were built for different target frameworks (")
                .Append(OldTargetFramework ?? "unknown").Append(" and ").Append(NewTargetFramework ?? "unknown")
                .Append("), so some of the changes can come from the frameworks and not from the versions.\n\n");
        }

        if (Changes.Count == 0)
            return builder.Append("No API changes.\n").ToString();

        int breaking = BreakingChanges.Count();
        builder.Append(breaking).Append(" breaking, ").Append(Changes.Count - breaking).Append(" non-breaking.\n");

        AppendSection(builder, "Breaking changes", Changes.Where(c => c.IsBreaking));
        AppendSection(builder, "Deprecated", Changes.Where(c => !c.IsBreaking && c.Kind == ApiChangeKind.Deprecated));
        AppendSection(builder, "Added", Changes.Where(c => !c.IsBreaking && c.Kind == ApiChangeKind.Added));
        AppendSection(builder, "Other changes", Changes.Where(c => !c.IsBreaking && c.Kind is ApiChangeKind.Changed or ApiChangeKind.Removed));

        return builder.ToString();
    }

    private static void AppendSection(StringBuilder builder, string title, IEnumerable<ApiChange> changes)
    {
        var groups = changes.GroupBy(c => c.Type).ToList();
        if (groups.Count == 0) return;

        builder.Append("\n## ").Append(title).Append('\n');

        foreach (var group in groups)
        {
            builder.Append("\n### ").Append(group.Key).Append("\n\n");
            foreach (var change in group)
            {
                builder.Append("- ").Append(change.Kind).Append(": ");
                if (change.OldSignature is not null && change.NewSignature is not null && change.OldSignature != change.NewSignature)
                    builder.Append('`').Append(change.OldSignature).Append("` → `").Append(change.NewSignature).Append('`');
                else
                    builder.Append('`').Append(change.NewSignature ?? change.OldSignature).Append('`');

                builder.Append(". ").Append(change.Description).Append('\n');
            }
        }
    }
}

/// <summary>
/// Compares two versions of an assembly by the documentation comment ids of their types and members.
/// </summary>
public static class ApiDiff
{
    /// <summary>
    /// Compares two descriptions. Both should be obtained with the same access level,
    /// normally <see cref="Input.AccessLevel.Protected"/>: everything a consumer can use or override.
    /// </summary>
    /// <param name="oldApi">The description of the old version.</param>
    /// <param name="newApi">The description of the new version.</param>
    /// <returns>The list of changes with the breaking ones marked.</returns>
    public static ApiDiffResult Compare(AssemblyDescription oldApi, AssemblyDescription newApi)
    {
        if (oldApi is null) throw new ArgumentNullException(nameof(oldApi));
        if (newApi is null) throw new ArgumentNullException(nameof(newApi));

        var changes = new List<ApiChange>();
        var oldTypes = ToDictionary(oldApi.Types, t => t.CommentId);
        var newTypes = ToDictionary(newApi.Types, t => t.CommentId);

        foreach (var (id, oldType) in oldTypes)
        {
            if (!newTypes.TryGetValue(id, out var newType))
            {
                changes.Add(new ApiChange
                {
                    Kind = ApiChangeKind.Removed, IsBreaking = true, CommentId = id, Type = oldType.FullName,
                    OldSignature = oldType.Signature, Description = "The type was removed."
                });
                continue;
            }

            if (oldType.Signature != newType.Signature)
            {
                bool isBreaking = !IsOnlyNullabilityChange(oldType, newType) && IsBreakingTypeChange(oldType, newType);
                changes.Add(new ApiChange
                {
                    Kind = ApiChangeKind.Changed, IsBreaking = isBreaking, CommentId = id, Type = newType.FullName,
                    OldSignature = oldType.Signature, NewSignature = newType.Signature,
                    Description = isBreaking
                        ? "The type declaration changed."
                        : IsOnlyNullabilityChange(oldType, newType)
                            ? NullabilityDescription
                            : "The type declaration changed in a compatible way."
                });
            }

            AddDeprecation(changes, oldType, newType, newType.FullName, newType.Signature);
            CompareMembers(changes, oldType, newType);
            CompareEnumMembers(changes, oldType, newType);
        }

        foreach (var (id, newType) in newTypes)
        {
            if (oldTypes.ContainsKey(id)) continue;

            changes.Add(new ApiChange
            {
                Kind = ApiChangeKind.Added, IsBreaking = false, CommentId = id, Type = newType.FullName,
                NewSignature = newType.Signature, Description = "The type was added."
            });
        }

        return new ApiDiffResult
        {
            OldName = oldApi.Name,
            OldVersion = oldApi.Version,
            NewName = newApi.Name,
            NewVersion = newApi.Version,
            OldTargetFramework = oldApi.TargetFramework,
            NewTargetFramework = newApi.TargetFramework,
            Changes = changes
                .OrderByDescending(c => c.IsBreaking)
                .ThenBy(c => c.Type, StringComparer.Ordinal)
                .ThenBy(c => c.CommentId, StringComparer.Ordinal)
                .ToList()
        };
    }

    private const string NullabilityDescription =
        "Only the nullable annotations changed: the compiled code keeps working, the compiler can report new warnings.";

    private static bool IsOnlyNullabilityChange(DocumentedElement oldElement, DocumentedElement newElement)
        => oldElement.CompatibilitySignature is not null
           && oldElement.CompatibilitySignature == newElement.CompatibilitySignature;

    /// <summary>Implementing one more interface or removing a restriction keeps the existing code working.</summary>
    private static bool IsBreakingTypeChange(TypeDescription oldType, TypeDescription newType)
    {
        var oldPayload = oldType.PayloadInfo;
        var newPayload = newType.PayloadInfo;

        return oldType.ElementType != newType.ElementType
               || oldType.BaseType != newType.BaseType
               || oldType.ReturnType != newType.ReturnType
               || oldPayload.AccessLevel != newPayload.AccessLevel
               || oldPayload.IsStatic != newPayload.IsStatic
               || !oldPayload.IsAbstract && newPayload.IsAbstract
               || !oldPayload.IsSealed && newPayload.IsSealed
               || oldType.Interfaces.Except(newType.Interfaces).Any()
               || !oldType.TypeParameters.Select(p => $"{p.Name}:{p.Constraints}")
                   .SequenceEqual(newType.TypeParameters.Select(p => $"{p.Name}:{p.Constraints}"))
               || !oldType.Parameters.Select(p => $"{p.Modifier} {p.Type} {p.Name}")
                   .SequenceEqual(newType.Parameters.Select(p => $"{p.Modifier} {p.Type} {p.Name}"));
    }

    private static void CompareMembers(List<ApiChange> changes, TypeDescription oldType, TypeDescription newType)
    {
        var oldMembers = ToDictionary(oldType.Members, m => m.CommentId);
        var newMembers = ToDictionary(newType.Members, m => m.CommentId);

        foreach (var (id, oldMember) in oldMembers)
        {
            if (!newMembers.TryGetValue(id, out var newMember))
            {
                changes.Add(new ApiChange
                {
                    Kind = ApiChangeKind.Removed, IsBreaking = true, CommentId = id, Type = newType.FullName,
                    OldSignature = oldMember.Signature,
                    Description = $"The {Describe(oldMember)} was removed or its parameter types changed."
                });
                continue;
            }

            if (oldMember.Signature != newMember.Signature)
            {
                bool onlyNullability = IsOnlyNullabilityChange(oldMember, newMember);
                changes.Add(new ApiChange
                {
                    Kind = ApiChangeKind.Changed, IsBreaking = !onlyNullability, CommentId = id, Type = newType.FullName,
                    OldSignature = oldMember.Signature, NewSignature = newMember.Signature,
                    Description = onlyNullability ? NullabilityDescription : $"The {Describe(newMember)} declaration changed."
                });
            }

            AddDeprecation(changes, oldMember, newMember, newType.FullName, newMember.Signature);
        }

        foreach (var (id, newMember) in newMembers)
        {
            if (oldMembers.ContainsKey(id)) continue;

            // A new abstract member breaks every existing implementation.
            bool mustBeImplemented = newMember.PayloadInfo.IsAbstract;
            changes.Add(new ApiChange
            {
                Kind = ApiChangeKind.Added, IsBreaking = mustBeImplemented, CommentId = id, Type = newType.FullName,
                NewSignature = newMember.Signature,
                Description = mustBeImplemented
                    ? $"The {Describe(newMember)} was added and has to be implemented by the existing {(newType.ElementType == ElementType.Interface ? "implementations" : "derived types")}."
                    : $"The {Describe(newMember)} was added."
            });
        }
    }

    private static void CompareEnumMembers(List<ApiChange> changes, TypeDescription oldType, TypeDescription newType)
    {
        var oldMembers = ToDictionary(oldType.EnumMembers, m => m.CommentId);
        var newMembers = ToDictionary(newType.EnumMembers, m => m.CommentId);

        foreach (var (id, oldMember) in oldMembers)
        {
            if (!newMembers.TryGetValue(id, out var newMember))
            {
                changes.Add(new ApiChange
                {
                    Kind = ApiChangeKind.Removed, IsBreaking = true, CommentId = id, Type = newType.FullName,
                    OldSignature = oldMember.ToString(), Description = "The enum member was removed."
                });
                continue;
            }

            if (oldMember.Value != newMember.Value)
            {
                changes.Add(new ApiChange
                {
                    Kind = ApiChangeKind.Changed, IsBreaking = true, CommentId = id, Type = newType.FullName,
                    OldSignature = oldMember.ToString(), NewSignature = newMember.ToString(),
                    Description = "The enum member value changed."
                });
            }

            AddDeprecation(changes, oldMember, newMember, newType.FullName, newMember.ToString());
        }

        foreach (var (id, newMember) in newMembers)
        {
            if (oldMembers.ContainsKey(id)) continue;

            changes.Add(new ApiChange
            {
                Kind = ApiChangeKind.Added, IsBreaking = false, CommentId = id, Type = newType.FullName,
                NewSignature = newMember.ToString(), Description = "The enum member was added."
            });
        }
    }

    private static void AddDeprecation(
        List<ApiChange> changes, DocumentedElement oldElement, DocumentedElement newElement, string type, string signature)
    {
        if (oldElement.IsObsolete || !newElement.IsObsolete) return;

        changes.Add(new ApiChange
        {
            Kind = ApiChangeKind.Deprecated, IsBreaking = false, CommentId = newElement.CommentId, Type = type,
            NewSignature = signature,
            Description = newElement.ObsoleteMessage is null ? "Marked as obsolete." : $"Marked as obsolete: {newElement.ObsoleteMessage}"
        });
    }

    private static string Describe(MemberDescription member) => member.MemberType.ToString().ToLowerInvariant();

    private static Dictionary<string, T> ToDictionary<T>(IEnumerable<T> items, Func<T, string> key)
    {
        var result = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var item in items) result.TryAdd(key(item), item);
        return result;
    }
}
