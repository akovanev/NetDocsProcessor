using Akov.NetDocsProcessor.Tool;

namespace Akov.NetDocsProcessor.IntegrationTests;

/// <summary>
/// The package lookup reads an environment variable, so the tests of this class must not run in parallel with others
/// that resolve packages. All the other tests pass paths to dll files.
/// </summary>
public class AssemblyLocatorTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("netdocs-packages").FullName;
    private readonly string? _previous = Environment.GetEnvironmentVariable("NUGET_PACKAGES");

    public AssemblyLocatorTests() => Environment.SetEnvironmentVariable("NUGET_PACKAGES", _root);

    public void Dispose()
    {
        Environment.SetEnvironmentVariable("NUGET_PACKAGES", _previous);
        Directory.Delete(_root, true);
    }

    private string AddAssembly(string package, string version, string framework, string? fileName = null, bool withXml = false)
    {
        string folder = Path.Combine(_root, package.ToLowerInvariant(), version, "lib", framework);
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, fileName ?? $"{package}.dll");
        File.Copy(TestPaths.ChilloutDll, path);
        if (withXml) File.WriteAllText(Path.ChangeExtension(path, ".xml"), "<doc><members /></doc>");
        return path;
    }

    [Fact]
    public void Resolve_Path_ReturnsTheFileAndItsXml()
    {
        var paths = AssemblyLocator.Resolve(TestPaths.ChilloutDll);

        Assert.Equal(TestPaths.ChilloutDll, paths.DllPath);
        Assert.Equal(Path.ChangeExtension(TestPaths.ChilloutDll, ".xml"), paths.XmlPath);
    }

    [Fact]
    public void Resolve_Package_TakesTheNewestStableVersion()
    {
        AddAssembly("My.Lib", "1.9.0", "net8.0");
        string expected = AddAssembly("My.Lib", "1.10.0", "net8.0", withXml: true);
        AddAssembly("My.Lib", "2.0.0-preview.1", "net8.0");
        AddAssembly("My.Lib", "1.10.0-rc.1", "net8.0");

        var paths = AssemblyLocator.Resolve("My.Lib");

        Assert.Equal(expected, paths.DllPath);
        Assert.Equal(Path.ChangeExtension(expected, ".xml"), paths.XmlPath);
    }

    [Fact]
    public void Resolve_Package_TakesAPrerelease_OnlyWhenThereIsNoStableVersion()
    {
        AddAssembly("My.Lib", "2.0.0-preview.1", "net8.0");
        string expected = AddAssembly("My.Lib", "2.1.0-preview.2", "net8.0");

        Assert.Equal(expected, AssemblyLocator.Resolve("my.lib").DllPath);
        Assert.EndsWith(
            Path.Combine("2.0.0-preview.1", "lib", "net8.0", "My.Lib.dll"),
            AssemblyLocator.Resolve("My.Lib@2.0.0-preview.1").DllPath);
    }

    [Fact]
    public void Resolve_Package_TakesTheRequestedVersion()
    {
        string expected = AddAssembly("My.Lib", "1.9.0", "net8.0");
        AddAssembly("My.Lib", "1.10.0", "net8.0");

        var paths = AssemblyLocator.Resolve("My.Lib@1.9.0");

        Assert.Equal(expected, paths.DllPath);
        Assert.Null(paths.XmlPath);
    }

    [Fact]
    public void Resolve_Package_TakesTheNewestFramework()
    {
        AddAssembly("My.Lib", "1.0.0", "net462");
        AddAssembly("My.Lib", "1.0.0", "netstandard2.0");
        AddAssembly("My.Lib", "1.0.0", "netcoreapp3.1");
        AddAssembly("My.Lib", "1.0.0", "net8.0");
        AddAssembly("My.Lib", "1.0.0", "net10.0-windows");
        string expected = AddAssembly("My.Lib", "1.0.0", "net10.0");
        AddAssembly("My.Lib", "1.0.0", "net9.0");

        Assert.Equal(expected, AssemblyLocator.Resolve("My.Lib").DllPath);
    }

    [Fact]
    public void Resolve_Package_FallsBackToTheFirstAssembly_WhenNoneIsNamedAsThePackage()
    {
        AddAssembly("My.Lib", "1.0.0", "netstandard2.0", "Zeta.dll");
        string expected = AddAssembly("My.Lib", "1.0.0", "netstandard2.0", "Alpha.dll");

        Assert.Equal(expected, AssemblyLocator.Resolve("My.Lib").DllPath);
    }

    [Fact]
    public void ResolvePair_Packages_TakesTheNewestFrameworkThatBothVersionsHave()
    {
        AddAssembly("My.Lib", "1.0.0", "net45");
        string expectedOld = AddAssembly("My.Lib", "1.0.0", "netstandard2.0");
        AddAssembly("My.Lib", "2.0.0", "net45");
        string expectedNew = AddAssembly("My.Lib", "2.0.0", "netstandard2.0");
        string newest = AddAssembly("My.Lib", "2.0.0", "net6.0");

        var (oldPaths, newPaths) = AssemblyLocator.ResolvePair("My.Lib@1.0.0", "My.Lib@2.0.0");

        Assert.Equal(expectedOld, oldPaths.DllPath);
        Assert.Equal(expectedNew, newPaths.DllPath);
        // A single package is still resolved to its newest framework.
        Assert.Equal(newest, AssemblyLocator.Resolve("My.Lib@2.0.0").DllPath);
    }

    [Fact]
    public void ResolvePair_WithoutACommonFramework_OrWithPaths_ResolvesEachSideOnItsOwn()
    {
        string oldPackage = AddAssembly("My.Lib", "1.0.0", "net45");
        string newPackage = AddAssembly("My.Lib", "2.0.0", "net8.0");
        AddAssembly("My.Lib", "2.0.0", "netstandard2.0");

        var packages = AssemblyLocator.ResolvePair("My.Lib@1.0.0", "My.Lib@2.0.0");
        var mixed = AssemblyLocator.ResolvePair(TestPaths.ChilloutDll, "My.Lib@2.0.0");

        Assert.Equal(oldPackage, packages.Old.DllPath);
        Assert.Equal(newPackage, packages.New.DllPath);
        Assert.Equal(TestPaths.ChilloutDll, mixed.Old.DllPath);
        Assert.Equal(newPackage, mixed.New.DllPath);
        Assert.Throws<CliException>(() => AssemblyLocator.ResolvePair("My.Lib@1.0.0", "Other.Lib"));
    }

    [Fact]
    public void Resolve_Unknown_Throws()
    {
        AddAssembly("My.Lib", "1.0.0", "net8.0");
        Directory.CreateDirectory(Path.Combine(_root, "empty.lib", "1.0.0"));

        Assert.Contains("neither a path to a dll nor a package", Assert.Throws<CliException>(() => AssemblyLocator.Resolve("Other.Lib")).Message);
        Assert.Contains("Available: 1.0.0", Assert.Throws<CliException>(() => AssemblyLocator.Resolve("My.Lib@3.0.0")).Message);
        Assert.Contains("has no assemblies", Assert.Throws<CliException>(() => AssemblyLocator.Resolve("Empty.Lib")).Message);
        Assert.Contains("was not found", Assert.Throws<CliException>(() => AssemblyLocator.Resolve("missing.dll")).Message);
        Assert.Contains("not specified", Assert.Throws<CliException>(() => AssemblyLocator.Resolve(" ")).Message);
        Assert.Contains("xml documentation file", Assert.Throws<CliException>(
            () => AssemblyLocator.Resolve(TestPaths.ChilloutDll, "missing.xml")).Message);
    }
}
