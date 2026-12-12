using Akov.NetDocsProcessor.Api;
using Akov.NetDocsProcessor.Input;
using Akov.NetDocsProcessor.Output;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Akov.NetDocsProcessor.Tests.Helpers;

/// <summary>
/// Compiles C# source to a dll and its xml documentation in a temporary folder.
/// </summary>
public sealed class TestAssembly : IDisposable
{
    private static readonly List<MetadataReference> FrameworkReferences =
        ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
        .Where(path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal)
                       || Path.GetFileName(path) is "mscorlib.dll" or "netstandard.dll")
        .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
        .ToList();

    private TestAssembly(string folder, string name)
    {
        Folder = folder;
        DllPath = Path.Combine(folder, $"{name}.dll");
        XmlPath = Path.Combine(folder, $"{name}.xml");
    }

    public string Folder { get; }
    public string DllPath { get; }
    public string XmlPath { get; }

    public AssemblyPaths Paths => new(DllPath, XmlPath);

    public static TestAssembly Compile(string source, string name = "TestLibrary", params TestAssembly[] references)
        => Compile(source, name, null, references);

    public static TestAssembly Compile(string source, string name, string? folder, params TestAssembly[] references)
    {
        folder ??= Path.Combine(Path.GetTempPath(), "netdocs-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var result = new TestAssembly(folder, name);

        var compilation = CSharpCompilation.Create(
            name,
            new[] { CSharpSyntaxTree.ParseText(source, new CSharpParseOptions(LanguageVersion.Latest, DocumentationMode.Parse)) },
            FrameworkReferences.Concat(references.Select(r => (MetadataReference)MetadataReference.CreateFromFile(r.DllPath))),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        using (var dll = File.Create(result.DllPath))
        using (var xml = File.Create(result.XmlPath))
        {
            var emit = compilation.Emit(dll, xmlDocumentationStream: xml);
            if (!emit.Success)
            {
                throw new InvalidOperationException("The test source does not compile: " +
                    string.Join(Environment.NewLine, emit.Diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error)));
            }
        }

        return result;
    }

    public AssemblyDescription Describe(
        AccessLevel accessLevel = AccessLevel.Public,
        DocTextFormat textFormat = DocTextFormat.Markdown)
        => new DocsProcessorApi().Describe(Paths, new GenerationSettings { AccessLevel = accessLevel, TextFormat = textFormat });

    public void Dispose()
    {
        try
        {
            Directory.Delete(Folder, true);
        }
        catch (IOException)
        {
            // The temporary folder is cleaned up by the system.
        }
    }
}

public static class AssemblyDescriptionExtensions
{
    public static TypeDescription Type(this AssemblyDescription assembly, string name)
        => Assert.Single(assembly.FindTypes(name));

    public static MemberDescription Member(this TypeDescription type, string name)
        => Assert.Single(type.Members, m => m.Name == name);
}
