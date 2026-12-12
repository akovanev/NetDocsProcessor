using Akov.NetDocsProcessor.Tool;

namespace Akov.NetDocsProcessor.IntegrationTests;

/// <summary>
/// The answers of the MCP tools have to stay small enough for the context of a model.
/// </summary>
public class LargeAssemblyTests
{
    private const int Limit = 82_000;

    [Fact]
    public void DescribeAssembly_LargeAssembly_ListsOnlyTheTypes()
    {
        // The C# compiler is a dependency of the library, so it is in the output folder.
        string roslyn = Path.Combine(AppContext.BaseDirectory, "Microsoft.CodeAnalysis.CSharp.dll");

        string result = NetDocsTools.DescribeAssembly(roslyn);

        Assert.StartsWith("// The full outline has ", result);
        Assert.Contains("so only the type declarations are listed", result);
        Assert.Contains("public abstract class CSharpSyntaxVisitor;", result);
        Assert.DoesNotContain("VisitIdentifierName", result);
        Assert.InRange(result.Length, 1_000, Limit);
    }

    [Fact]
    public void DescribeAssembly_HugeAssembly_ListsOnlyTheNamespaces()
    {
        string coreLibrary = typeof(object).Assembly.Location;

        string result = NetDocsTools.DescribeAssembly(coreLibrary);

        Assert.Contains("so only its namespaces are listed", result);
        Assert.Matches(@"\nnamespace System\.Collections\.Generic // \d+ types\n", result);
        Assert.DoesNotContain("class", result);
        Assert.InRange(result.Length, 500, Limit);
    }

    [Fact]
    public void DescribeAssembly_NamespaceOfAHugeAssembly_IsOutlined()
    {
        string coreLibrary = typeof(object).Assembly.Location;

        string result = NetDocsTools.DescribeAssembly(coreLibrary, "System.Collections.ObjectModel");

        Assert.Contains("namespace System.Collections.ObjectModel\n{", result);
        Assert.Contains("public class ObservableCollection<T>", result.Replace("ReadOnlyCollection<T>", "ObservableCollection<T>"));
        Assert.InRange(result.Length, 500, Limit);
    }
}
