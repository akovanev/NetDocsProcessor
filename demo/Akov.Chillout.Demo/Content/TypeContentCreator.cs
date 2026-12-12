using System.Text;
using Akov.Chillout.Demo.Markdown;
using Akov.NetDocsProcessor.Extensions;
using Akov.NetDocsProcessor.Output;

namespace Akov.Chillout.Demo.Content;

public static class TypeContentCreator
{
    public static string Create(TypeDescription description)
    {
        var builder = new StringBuilder();

        // The page of a type is located in the folder of its namespace.
        string typeFolder = description.Self.Url.TrimBeforeLast('/');

        builder
            .AppendLine(Format.H1(Format.Escape(description.Self.DisplayName)))
            .AppendLine(Format.CodeBlock(description.Signature))
            .AppendLine()
            .AppendTextIfAny(description.Summary)
            .AppendTextIfAny(Format.Italic(description.Remarks))
            .AppendTextIfAny(description.Example)
            .AppendMembersIfAny("Constructors", typeFolder, description.Constructors)
            .AppendMembersIfAny("Fields", typeFolder, description.Fields)
            .AppendMembersIfAny("Properties", typeFolder, description.Properties)
            .AppendMembersIfAny("Methods", typeFolder, description.Methods)
            .AppendMembersIfAny("Operators", typeFolder, description.Operators)
            .AppendMembersIfAny("Events", typeFolder, description.Events)
            .AppendEnumMembersIfAny("Members", description.EnumMembers)
            .Append("Namespace ")
            .AppendLine(Format.Url($"../{description.Namespace.Url}.md", description.Namespace.DisplayName));

        return builder.ToString();
    }

    private static StringBuilder AppendMembersIfAny(
        this StringBuilder builder,
        string name,
        string typeFolder,
        List<MemberDescription> members)
    {
        if (!members.Any()) return builder;

        builder
            .AppendLine(Format.H3(name))
            .Append(Table.CreateHeaders("Name", "Description"))
            .ForEach(members, member =>
            {
                // The member url starts with the type url: Namespace/Type/methods/name.
                string relativePath = $"{typeFolder}/{member.Self.Url.TrimRoot(member.Parent.Url)}";
                builder.Append(Table.AddRow(
                    Format.Url($"{relativePath}.md", Format.Escape(member.Self.DisplayName)),
                    member.Summary.WithoutNewLines() ?? ""));
            })
            .AppendLine();

        return builder;
    }

    private static StringBuilder AppendEnumMembersIfAny(
        this StringBuilder builder,
        string name,
        List<EnumMemberDescription> members)
    {
        if (!members.Any()) return builder;

        builder
            .AppendLine(Format.H3(name))
            .Append(Table.CreateHeaders("Name", "Value", "Description"))
            .ForEach(members, member =>
            {
                builder.Append(Table.AddRow(member.Name, member.Value ?? "", member.Summary.WithoutNewLines() ?? ""));
            })
            .AppendLine();

        return builder;
    }
}
