using System.Text;
using Akov.Chillout.Demo.Markdown;
using Akov.NetDocsProcessor.Extensions;
using Akov.NetDocsProcessor.Output;

namespace Akov.Chillout.Demo.Content;

public static class MemberContentCreator
{
    public static string Create(MemberDescription description)
    {
        var builder = new StringBuilder();

        builder
            .AppendLine(Format.H1(Format.Escape(description.Name)))
            .AppendLine(Format.CodeBlock(description.Signature))
            .AppendLine()
            .AppendTextIfAny(description.IsObsolete ? Format.Bold($"Obsolete. {description.ObsoleteMessage}") : null)
            .AppendTextIfAny(description.Summary)
            .AppendTextIfAny(Format.Italic(description.Remarks))
            .AppendTextIfAny(description.Example);

        if (description.Parameters.Any())
        {
            builder.AppendLine(Format.H3("Parameters"))
                .Append(Table.CreateHeaders("Name", "Type", "Description"));
            foreach (var parameter in description.Parameters)
            {
                builder.Append(Table.AddRow(
                    parameter.Name ?? "", Format.Code(parameter.Type ?? ""), parameter.Text.WithoutNewLines() ?? ""));
            }
            builder.AppendLine();
        }

        if (description.Returns is not null)
        {
            builder.AppendLine(Format.H3("Returns")).AppendLine(description.Returns).AppendLine();
        }

        if (description.Exceptions.Any())
        {
            builder.AppendLine(Format.H3("Exceptions"))
                .Append(Table.CreateHeaders("Name", "Description"));
            foreach (var exception in description.Exceptions)
            {
                builder.Append(Table.AddRow(exception.Type ?? "", exception.Text.WithoutNewLines() ?? ""));
            }
            builder.AppendLine();
        }

        // The member page is located in Namespace/Type/kind, the type page is in Namespace.
        builder.Append("Type ")
            .AppendLine(Format.Url(
                $"../../{description.Parent.Url.TrimBeforeLast('/')}.md",
                Format.Escape(description.Parent.DisplayName)));

        return builder.ToString();
    }
}
