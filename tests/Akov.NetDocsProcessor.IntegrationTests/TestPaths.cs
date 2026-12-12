using Akov.NetDocsProcessor.Input;

namespace Akov.NetDocsProcessor.IntegrationTests;

internal static class TestPaths
{
    public static string ChilloutDll => Path.Combine(AppContext.BaseDirectory, "Akov.Chillout.dll");

    public static AssemblyPaths Chillout
        => new(ChilloutDll, Path.Combine(AppContext.BaseDirectory, "Akov.Chillout.xml"));

    /// <summary>
    /// The tool in its own output folder. The copy next to the tests cannot be started as a process,
    /// because its dependencies there are resolved for the framework of the tests.
    /// </summary>
    public static string ToolDll
    {
        get
        {
            // The tests run from tests/<project>/bin/<configuration>/<framework>.
            var output = new DirectoryInfo(AppContext.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
            string configuration = output.Parent!.Name;

            var root = output;
            while (root is not null && !File.Exists(Path.Combine(root.FullName, "Akov.NetDocsProcessor.sln")))
                root = root.Parent;

            if (root is null) throw new InvalidOperationException("The solution folder was not found.");

            return Path.Combine(
                root.FullName, "src", "Akov.NetDocsProcessor.Tool", "bin", configuration, "net10.0", "netdocs.dll");
        }
    }
}
