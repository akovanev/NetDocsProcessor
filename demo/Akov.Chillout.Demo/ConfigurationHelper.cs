using Akov.NetDocsProcessor.Input;

namespace Akov.Chillout.Demo;

public class ConfigurationHelper
{
    private const string DllPath = "Akov.Chillout.dll";
    private const string XmlPath = "Akov.Chillout.xml";

    public static AssemblyPaths GetAssemblyPaths()
    {
        string fullDllPath = Path.Combine(AppContext.BaseDirectory, DllPath);
        string fullXmlPath = Path.Combine(AppContext.BaseDirectory, XmlPath);
        return new AssemblyPaths(fullDllPath, fullXmlPath);
    }
}
