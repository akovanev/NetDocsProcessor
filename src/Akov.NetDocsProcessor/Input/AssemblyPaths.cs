namespace Akov.NetDocsProcessor.Input;

/// <summary>
/// Provides the paths for an assembly and its documentation.
/// </summary>
public class AssemblyPaths
{
    /// <summary>
    /// Fill out the path for an assembly. The documentation file is taken from the same folder if it exists there.
    /// </summary>
    /// <param name="dllPath">The path to the assembly file.</param>
    /// <exception cref="ArgumentNullException">The path is null.</exception>
    /// <exception cref="ArgumentException">The path does not end with <c>.dll</c>.</exception>
    public AssemblyPaths(string dllPath)
    {
        DllPath = dllPath ?? throw new ArgumentNullException(nameof(dllPath));
        if (!dllPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"The `{nameof(dllPath)}` should be ending with `.dll`.");

        string xmlPath = Path.ChangeExtension(dllPath, ".xml");
        XmlPath = File.Exists(xmlPath) ? xmlPath : null;
    }

    /// <summary>
    /// Fill out the paths for an assembly and its documentation.
    /// </summary>
    /// <param name="dllPath">The path to the assembly file.</param>
    /// <param name="xmlPath">The path to the generated documentation file.</param>
    /// <exception cref="ArgumentNullException">One of the paths is null.</exception>
    /// <exception cref="ArgumentException">One of the paths has an unexpected extension.</exception>
    public AssemblyPaths(string dllPath, string xmlPath)
    {
        DllPath = dllPath ?? throw new ArgumentNullException(nameof(dllPath));
        XmlPath = xmlPath ?? throw new ArgumentNullException(nameof(xmlPath));
        if (!dllPath.EndsWith(".dll", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"The `{nameof(dllPath)}` should be ending with `.dll`.");
        if (!xmlPath.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException($"The `{nameof(xmlPath)}` should be ending with `.xml`.");
    }

    /// <summary>
    /// The path to the assembly file.
    /// </summary>
    public string DllPath { get; }

    /// <summary>
    /// The path to the generated documentation file, or null when the assembly has no documentation file.
    /// </summary>
    public string? XmlPath { get; }
}
