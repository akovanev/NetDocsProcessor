using Akov.NetDocsProcessor.Input;

#pragma warning disable CS8604

namespace Akov.NetDocsProcessor.Tests.Input;

public class AssemblyPathsTests
{
    [Theory]
    [InlineData(@"c:\dev\example.dll", null)]
    [InlineData(null, @"c:\dev\example.xml")]
    public void NewAssemblyPaths_NullValues_Throws(string? dllPath, string? xmlPath)
    {
        Assert.Throws<ArgumentNullException>(() => new AssemblyPaths(dllPath, xmlPath));
    }

    [Theory]
    [InlineData(@"c:\dev\example", @"c:\dev\example.xml", nameof(dllPath), ".dll")]
    [InlineData(@"c:\dev\example.dll", @"c:\dev\example", nameof(xmlPath), ".xml")]
    public void NewAssemblyPaths_InvalidPaths_Throws(string dllPath, string xmlPath, string invalidInputParameterName, string invalidPathEnding)
    {
        var exception = Assert.Throws<ArgumentException>(() => new AssemblyPaths(dllPath, xmlPath));
        Assert.Equal($"The `{invalidInputParameterName}` should be ending with `{invalidPathEnding}`.", exception.Message);
    }

    [Fact]
    public void NewAssemblyPaths_DllOnly_NullDll_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => new AssemblyPaths(null!));
    }

    [Fact]
    public void NewAssemblyPaths_DllOnly_WithoutXmlFile_HasNoXmlPath()
    {
        var paths = new AssemblyPaths(Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.dll"));
        Assert.Null(paths.XmlPath);
    }

    [Fact]
    public void NewAssemblyPaths_DllOnly_FindsXmlFileNextToDll()
    {
        string folder = Directory.CreateTempSubdirectory("netdocs-paths").FullName;
        try
        {
            string xmlPath = Path.Combine(folder, "example.xml");
            File.WriteAllText(xmlPath, "<doc/>");

            var paths = new AssemblyPaths(Path.Combine(folder, "example.dll"));

            Assert.Equal(xmlPath, paths.XmlPath);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
