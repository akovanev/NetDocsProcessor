using Akov.NetDocsProcessor.Input;
using Akov.NetDocsProcessor.Metadata;
using Akov.NetDocsProcessor.Output;
using Akov.NetDocsProcessor.Xml;

namespace Akov.NetDocsProcessor.Api;

/// <summary>
/// The docs generator.
/// </summary>
public class DocsProcessorApi
{
    /// <summary>
    /// Obtains data from a .net assembly and its generated xml documentation.
    /// The assembly is read as metadata only: it is not loaded into the process and its code is never executed.
    /// </summary>
    /// <param name="assemblyPaths">Paths to the source files.</param>
    /// <param name="settings">The generation settings.</param>
    /// <returns>The assembly description with the namespaces, types and members.</returns>
    /// <exception cref="FileNotFoundException">The assembly or the xml file does not exist.</exception>
    /// <exception cref="InvalidOperationException">The assembly or the xml file cannot be read.</exception>
    public virtual AssemblyDescription Describe(AssemblyPaths assemblyPaths, GenerationSettings? settings = null)
    {
        if (assemblyPaths is null) throw new ArgumentNullException(nameof(assemblyPaths));
        settings ??= new GenerationSettings();

        var loaded = AssemblyLoader.Load(assemblyPaths.DllPath, settings);
        var builder = new ApiModelBuilder(loaded.Assembly, settings);
        var assembly = builder.Build();

        if (assemblyPaths.XmlPath is null) return assembly;

        var docs = XmlDocFile.Load(assemblyPaths.XmlPath);
        assembly.HasXmlDocumentation = true;

        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        var urls = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var type in assembly.Types)
        {
            names.TryAdd(type.CommentId, type.Self.DisplayName);
            urls.TryAdd(type.CommentId, type.Self.Url);

            foreach (var member in type.Members)
            {
                names.TryAdd(member.CommentId, $"{type.Self.DisplayName}.{member.Name}");
                urls.TryAdd(member.CommentId, member.Self.Url);
            }

            foreach (var member in type.EnumMembers)
            {
                names.TryAdd(member.CommentId, $"{type.Self.DisplayName}.{member.Name}");
                urls.TryAdd(member.CommentId, type.Self.Url);
            }
        }

        var renderer = new DocTextRenderer(
            settings.TextFormat,
            cref => names.TryGetValue(cref, out string? name) ? name : DocTextRenderer.GetShortReferenceName(cref));
        var applier = new XmlCommentApplier(loaded.Compilation, docs, renderer, names, urls);

        foreach (var (element, symbol) in builder.Elements)
            applier.Apply(element, symbol);

        foreach (var type in assembly.Types)
            applier.ApplyRecordParameters(type);

        return assembly;
    }

    /// <summary>
    /// Obtains data from .net assemblies and generated xml documentation.
    /// </summary>
    /// <param name="assemblyPaths">Paths to the source files.</param>
    /// <param name="settings">The generation settings.</param>
    /// <returns>The namespaces with the types and members.</returns>
    public virtual IEnumerable<NamespaceDescription> ObtainDocumentation(
        AssemblyPaths assemblyPaths,
        GenerationSettings? settings = null)
        => Describe(assemblyPaths, settings).Namespaces;
}
