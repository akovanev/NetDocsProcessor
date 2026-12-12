using Akov.Chillout.Demo.Content;
using Akov.NetDocsProcessor.Api;
using Akov.NetDocsProcessor.Input;
using Akov.NetDocsProcessor.Output;
using Akov.NetDocsProcessor.Rendering;

namespace Akov.Chillout.Demo.Generation;

public class DocsFileGenerator
{
    public const string OutlineFileName = "Api.outline.cs";

    /// <summary>
    /// Writes the documentation files and returns their number.
    /// </summary>
    public static int Run(string docsFolder, AssemblyPaths paths)
    {
        var assembly = new DocsProcessorApi().Describe(
            paths,
            new GenerationSettings { AccessLevel = AccessLevel.Protected });

        int count = 0;

        void Write(string relativeUrl, string content)
        {
            // The urls always use forward slashes, which every platform accepts as a path separator.
            string path = Path.Combine(docsFolder, relativeUrl);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, content);
            count++;
        }

        Write("Index.md", IndexContentCreator.Create(assembly.Namespaces));

        // The whole API in the shape a language model reads best.
        Write(OutlineFileName, assembly.ToOutline());

        foreach (var @namespace in assembly.Namespaces)
        {
            Write($"{@namespace.Self.Url}.md", NamespaceContentCreator.Create(@namespace));

            foreach (var type in @namespace.Types)
            {
                Write($"{type.Self.Url}.md", TypeContentCreator.Create(type));

                foreach (var member in type.Members)
                    Write($"{member.Self.Url}.md", MemberContentCreator.Create(member));
            }
        }

        return count;
    }
}
