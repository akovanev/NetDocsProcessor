using System.Globalization;
using Akov.NetDocsProcessor.Input;

namespace Akov.NetDocsProcessor.Tool;

/// <summary>
/// Finds the assembly and its documentation file by a path or by a NuGet package id.
/// </summary>
public static class AssemblyLocator
{
    /// <summary>
    /// Resolves the assembly to process.
    /// </summary>
    /// <param name="assembly">
    /// A path to a dll, or a NuGet package id with an optional version (<c>Newtonsoft.Json</c>,
    /// <c>Newtonsoft.Json@13.0.3</c>) that is looked up in the global packages folder.
    /// Without a version the newest stable one is taken, or the newest prerelease when there is no stable.
    /// </param>
    /// <param name="xmlPath">The path to the xml documentation file, when it is not next to the dll.</param>
    /// <returns>The paths to the assembly and its documentation.</returns>
    /// <exception cref="CliException">The assembly cannot be found.</exception>
    public static AssemblyPaths Resolve(string assembly, string? xmlPath = null)
    {
        if (string.IsNullOrWhiteSpace(assembly))
            throw new CliException("The assembly is not specified.");

        string dllPath;
        if (IsPath(assembly))
        {
            dllPath = Path.GetFullPath(assembly);
            if (!File.Exists(dllPath)) throw new CliException($"The assembly file {assembly} was not found.");
        }
        else
        {
            dllPath = ResolvePackage(assembly);
        }

        if (xmlPath is null) return new AssemblyPaths(dllPath);

        if (!File.Exists(xmlPath)) throw new CliException($"The xml documentation file {xmlPath} was not found.");
        return new AssemblyPaths(dllPath, Path.GetFullPath(xmlPath));
    }

    /// <summary>
    /// Resolves two versions of an assembly to compare. When both are NuGet packages, the newest target framework
    /// that both of them have is taken, so the comparison is not distorted by the differences between the frameworks.
    /// </summary>
    /// <param name="oldAssembly">The old version: a path to a dll or a package id with a version.</param>
    /// <param name="newAssembly">The new version: a path to a dll or a package id with a version.</param>
    /// <returns>The paths of both versions.</returns>
    /// <exception cref="CliException">One of the assemblies cannot be found.</exception>
    public static (AssemblyPaths Old, AssemblyPaths New) ResolvePair(string oldAssembly, string newAssembly)
    {
        if (IsPath(oldAssembly) || IsPath(newAssembly) || string.IsNullOrWhiteSpace(oldAssembly) || string.IsNullOrWhiteSpace(newAssembly))
            return (Resolve(oldAssembly), Resolve(newAssembly));

        var oldFrameworks = GetFrameworkFolders(FindVersionFolder(oldAssembly)).Select(Path.GetFileName).ToList();
        var newFrameworks = GetFrameworkFolders(FindVersionFolder(newAssembly)).Select(Path.GetFileName).ToList();

        string? common = oldFrameworks
            .Intersect(newFrameworks, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(f => FrameworkKey(f!))
            .FirstOrDefault();

        return (new AssemblyPaths(ResolvePackage(oldAssembly, common)), new AssemblyPaths(ResolvePackage(newAssembly, common)));
    }

    private static bool IsPath(string assembly) => assembly.EndsWith(".dll", StringComparison.OrdinalIgnoreCase);

    private static string ResolvePackage(string package, string? framework = null)
    {
        string id = package.Split('@', 2)[0];
        string versionFolder = FindVersionFolder(package);

        string? frameworkFolder = GetFrameworkFolders(versionFolder)
            .Where(d => framework is null || string.Equals(Path.GetFileName(d), framework, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(d => FrameworkKey(Path.GetFileName(d)))
            .FirstOrDefault();

        if (frameworkFolder is null)
            throw new CliException($"The package {id} {Path.GetFileName(versionFolder)} has no assemblies in its lib folder.");

        var assemblies = Directory.GetFiles(frameworkFolder, "*.dll");
        return assemblies.FirstOrDefault(f => string.Equals(Path.GetFileNameWithoutExtension(f), id, StringComparison.OrdinalIgnoreCase))
               ?? assemblies.OrderBy(f => f, StringComparer.Ordinal).First();
    }

    private static string FindVersionFolder(string package)
    {
        string[] parts = package.Split('@', 2);
        string id = parts[0];
        string? version = parts.Length > 1 ? parts[1] : null;

        string root = Environment.GetEnvironmentVariable("NUGET_PACKAGES") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".nuget", "packages");

        string packageFolder = Path.Combine(root, id.ToLowerInvariant());
        if (!Directory.Exists(packageFolder))
            throw new CliException(
                $"'{package}' is neither a path to a dll nor a package in {root}. Restore the package first or pass the path to the dll.");

        string? versionFolder = version is not null
            ? Path.Combine(packageFolder, version.ToLowerInvariant())
            : Directory.GetDirectories(packageFolder).OrderByDescending(d => VersionKey(Path.GetFileName(d))).FirstOrDefault();

        if (versionFolder is null || !Directory.Exists(versionFolder))
            throw new CliException(
                $"The version {version} of the package {id} was not found. Available: " +
                string.Join(", ", Directory.GetDirectories(packageFolder).Select(Path.GetFileName)) + ".");

        return versionFolder;
    }

    private static IEnumerable<string> GetFrameworkFolders(string versionFolder)
    {
        string libFolder = Path.Combine(versionFolder, "lib");
        return Directory.Exists(libFolder)
            ? Directory.GetDirectories(libFolder).Where(d => Directory.EnumerateFiles(d, "*.dll").Any())
            : Enumerable.Empty<string>();
    }

    /// <summary>A stable version is preferred to any prerelease, then the highest number wins.</summary>
    private static (bool IsStable, Version Number, string Label) VersionKey(string folder)
    {
        string[] parts = folder.Split('-', 2);
        string numbers = parts[0].Split('+')[0];
        return (parts.Length == 1, Version.TryParse(numbers, out var parsed) ? parsed : new Version(0, 0), parts.Length > 1 ? parts[1] : string.Empty);
    }

    /// <summary>The newest modern .NET first, then .NET Core, .NET Standard and .NET Framework.</summary>
    private static (int Group, double Version, int Generic) FrameworkKey(string folder)
    {
        string name = folder.ToLowerInvariant();
        int generic = name.Contains('-') ? 0 : 1;
        name = name.Split('-')[0];

        static double Parse(string text)
            => double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) ? value : 0;

        if (name.StartsWith("netstandard", StringComparison.Ordinal)) return (1, Parse(name[11..]), generic);
        if (name.StartsWith("netcoreapp", StringComparison.Ordinal)) return (2, Parse(name[10..]), generic);
        if (name.StartsWith("net", StringComparison.Ordinal))
        {
            string version = name[3..];
            return version.Contains('.') ? (3, Parse(version), generic) : (0, Parse(version), generic);
        }

        return (-1, 0, generic);
    }
}
