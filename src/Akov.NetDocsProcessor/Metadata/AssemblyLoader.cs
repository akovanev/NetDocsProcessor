using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using Akov.NetDocsProcessor.Input;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Akov.NetDocsProcessor.Metadata;

internal sealed record LoadedAssembly(CSharpCompilation Compilation, IAssemblySymbol Assembly);

/// <summary>
/// Reads an assembly as metadata only. Nothing is loaded into the current process, so the assembly
/// is never executed and its dependencies do not have to be resolvable.
/// </summary>
internal static class AssemblyLoader
{
    public static LoadedAssembly Load(string dllPath, GenerationSettings settings)
    {
        string fullPath = Path.GetFullPath(dllPath);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"The assembly file {dllPath} was not found.", fullPath);

        if (!IsManagedAssembly(fullPath))
            throw new InvalidOperationException($"The file {dllPath} is not a .NET assembly.");

        var target = MetadataReference.CreateFromFile(fullPath);
        var references = new List<MetadataReference> { target };
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.GetFileNameWithoutExtension(fullPath) };

        void Add(string path)
        {
            if (!path.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) return;
            string name = Path.GetFileNameWithoutExtension(path);
            if (names.Contains(name) || !IsManagedAssembly(path)) return;

            names.Add(name);
            references.Add(MetadataReference.CreateFromFile(path));
        }

        void AddFolder(string? folder)
        {
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
            foreach (string file in Directory.EnumerateFiles(folder, "*.dll").OrderBy(f => f, StringComparer.Ordinal))
                Add(file);
        }

        // The order defines the priority: explicit references, then the neighbours, then the framework.
        foreach (string path in settings.ReferencePaths)
        {
            if (Directory.Exists(path)) AddFolder(path);
            else if (File.Exists(path)) Add(Path.GetFullPath(path));
        }

        AddFolder(Path.GetDirectoryName(fullPath));

        if (settings.UseFrameworkReferences)
        {
            foreach (string path in GetFrameworkAssemblies())
                Add(path);
        }

        var compilation = CSharpCompilation.Create(
            "Akov.NetDocsProcessor.Analysis",
            references: references,
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                metadataImportOptions: MetadataImportOptions.All));

        if (compilation.GetAssemblyOrModuleSymbol(target) is not IAssemblySymbol assembly)
            throw new InvalidOperationException($"The file {dllPath} is not a .NET assembly.");

        return new LoadedAssembly(compilation, assembly);
    }

    private static IEnumerable<string> GetFrameworkAssemblies()
    {
        string? runtimeFolder = Path.GetDirectoryName(typeof(object).Assembly.Location);

        if (AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES") is string trusted)
        {
            string appFolder = AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var paths = trusted
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Where(path => !string.Equals(Path.GetDirectoryName(path), appFolder, StringComparison.OrdinalIgnoreCase))
                .ToList();

            if (paths.Count > 0) return paths;
        }

        return runtimeFolder is not null && Directory.Exists(runtimeFolder)
            ? Directory.EnumerateFiles(runtimeFolder, "*.dll")
            : Enumerable.Empty<string>();
    }

    private static bool IsManagedAssembly(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            using var reader = new PEReader(stream);
            return reader.HasMetadata && reader.GetMetadataReader().IsAssembly;
        }
        catch (Exception e) when (e is BadImageFormatException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
