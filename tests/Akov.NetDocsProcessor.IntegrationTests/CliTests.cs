using System.Text.Json;
using Akov.NetDocsProcessor.Tool;

namespace Akov.NetDocsProcessor.IntegrationTests;

public class CliTests
{
    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(params string[] args)
    {
        var output = new StringWriter();
        var error = new StringWriter();
        int exitCode = await Cli.RunAsync(args, output, error);
        return (exitCode, output.ToString().ReplaceLineEndings("\n"), error.ToString());
    }

    [Theory]
    [InlineData]
    [InlineData("--help")]
    [InlineData("outline", "--help")]
    public async Task Help_IsShown(params string[] args)
    {
        var (exitCode, output, _) = await RunAsync(args);

        Assert.Equal(0, exitCode);
        Assert.Contains("netdocs outline  <assembly>", output);
        Assert.Contains("netdocs mcp", output);
    }

    [Fact]
    public async Task Outline_WritesThePublicApi()
    {
        var (exitCode, output, error) = await RunAsync("outline", TestPaths.ChilloutDll);

        Assert.Equal(0, exitCode);
        Assert.Empty(error);
        Assert.StartsWith("// Akov.Chillout 1.0.0", output);
        Assert.Contains("public string GetAwesomeGreeting(string name);", output);
        Assert.DoesNotContain("protected", output);
    }

    [Fact]
    public async Task Outline_Options_AreApplied()
    {
        var (_, withProtected, _) = await RunAsync("outline", TestPaths.ChilloutDll, "--access", "protected");
        var (_, oneNamespace, _) = await RunAsync("outline", TestPaths.ChilloutDll, "--namespace", "Akov.Chillout.Traveling.Models");
        var (_, oneType, _) = await RunAsync("outline", TestPaths.ChilloutDll, "--type", "country", "--no-summaries");
        var (_, typesOnly, _) = await RunAsync("outline", TestPaths.ChilloutDll, "--types-only");

        Assert.Contains("protected event AddCountryDelegate? OnAddCountry;", withProtected);
        Assert.Contains("public class Country", oneNamespace);
        Assert.DoesNotContain("GoCrazyTravelerService", oneNamespace);
        Assert.Contains("public class Country", oneType);
        Assert.DoesNotContain("///", oneType);
        Assert.DoesNotContain("public enum CountryType", oneType);
        Assert.Contains("public class Country;", typesOnly);
    }

    [Fact]
    public async Task Type_WritesTheDetails()
    {
        var (exitCode, output, _) = await RunAsync("type", TestPaths.ChilloutDll, "GoCrazyTravelerService");

        Assert.Equal(0, exitCode);
        Assert.StartsWith("# GoCrazyTravelerService (class)", output);
        Assert.Contains("- Throws `ArgumentException`: Wrong traveler.", output);
        Assert.Contains("- Returns: Greeting string.", output);
    }

    [Fact]
    public async Task Search_FindsDeclarationsAndSummaries()
    {
        var (exitCode, output, _) = await RunAsync("search", TestPaths.ChilloutDll, "greeting");
        var (_, nothing, _) = await RunAsync("search", TestPaths.ChilloutDll, "no-such-thing");

        Assert.Equal(0, exitCode);
        Assert.Contains("1 match(es) for 'greeting' in Akov.Chillout", output);
        Assert.Contains(
            "- Akov.Chillout.Traveling.Services.GoCrazyTravelerService: `public string GetAwesomeGreeting(string name)` — Awesome method.",
            output);
        Assert.Contains("Nothing in Akov.Chillout matches 'no-such-thing'.", nothing);
    }

    [Fact]
    public async Task Json_IsValid()
    {
        var (exitCode, output, _) = await RunAsync("json", TestPaths.ChilloutDll);
        var (_, type, _) = await RunAsync("json", TestPaths.ChilloutDll, "--type", "CountryType");

        Assert.Equal(0, exitCode);
        Assert.Equal("Akov.Chillout", JsonDocument.Parse(output).RootElement.GetProperty("name").GetString());
        Assert.Equal(2, JsonDocument.Parse(type).RootElement.GetProperty("enumMembers").GetArrayLength());
    }

    [Fact]
    public async Task Markdown_WritesEveryType()
    {
        var (exitCode, output, _) = await RunAsync("markdown", TestPaths.ChilloutDll);

        Assert.Equal(0, exitCode);
        Assert.StartsWith("# Akov.Chillout 1.0.0", output);
        Assert.Contains("\n## VisitedList (class)\n", output);
    }

    [Fact]
    public async Task Gaps_ReportsCoverage_AndCanFail()
    {
        var (exitCode, output, _) = await RunAsync("gaps", TestPaths.ChilloutDll);
        var (failed, _, _) = await RunAsync("gaps", TestPaths.ChilloutDll, "--fail-under", "99.5");
        var (passed, _, _) = await RunAsync("gaps", TestPaths.ChilloutDll, "--fail-under", "10");

        Assert.Equal(0, exitCode);
        Assert.StartsWith("# Documentation coverage: Akov.Chillout", output);
        Assert.Contains("- `CountryType.Dangerous`: missing summary", output);
        Assert.Equal(2, failed);
        Assert.Equal(0, passed);
    }

    [Fact]
    public async Task Diff_OfTheSameAssembly_HasNoChanges()
    {
        var (exitCode, output, _) = await RunAsync("diff", TestPaths.ChilloutDll, TestPaths.ChilloutDll, "--fail-on-breaking");

        Assert.Equal(0, exitCode);
        Assert.Contains("No API changes.", output);
    }

    [Fact]
    public async Task Diff_AgainstAnotherAssembly_FailsOnBreakingChanges()
    {
        // The library itself has nothing in common with the demo, so everything is removed and added.
        string other = typeof(Api.DocsProcessorApi).Assembly.Location;

        var (exitCode, output, _) = await RunAsync("diff", TestPaths.ChilloutDll, other, "--fail-on-breaking");
        var (withoutFlag, _, _) = await RunAsync("diff", TestPaths.ChilloutDll, other);

        Assert.Equal(2, exitCode);
        Assert.Equal(0, withoutFlag);
        Assert.Contains("## Breaking changes", output);
        Assert.Contains("- Removed: `public class Country`. The type was removed.", output);
        Assert.Contains("- Added: `public class DocsProcessorApi`. The type was added.", output);
    }

    [Fact]
    public async Task Output_WritesToTheFile()
    {
        string file = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.txt");
        try
        {
            var (exitCode, output, _) = await RunAsync("outline", TestPaths.ChilloutDll, "--output", file);

            Assert.Equal(0, exitCode);
            Assert.Contains("Written to", output);
            Assert.StartsWith("// Akov.Chillout", await File.ReadAllTextAsync(file));
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Theory]
    [InlineData("is neither a path to a dll nor a package", "outline", "No.Such.Package")]
    [InlineData("was not found", "outline", "missing.dll")]
    [InlineData("Unknown command 'explode'", "explode", "x.dll")]
    [InlineData("The assembly is not specified", "outline")]
    [InlineData("The option --type needs a value", "outline", "x.dll", "--type")]
    public async Task InvalidInput_ReturnsOneAndExplains(string message, params string[] args)
    {
        var (exitCode, output, error) = await RunAsync(args);

        Assert.Equal(1, exitCode);
        Assert.Empty(output);
        Assert.Contains(message, error);
    }

    [Fact]
    public async Task InvalidInput_OfKnownAssembly_ReturnsOneAndExplains()
    {
        var (unknownType, _, typeError) = await RunAsync("type", TestPaths.ChilloutDll, "Countri");
        var (unknownAccess, _, accessError) = await RunAsync("outline", TestPaths.ChilloutDll, "--access", "everything");
        var (unknownNamespace, _, namespaceError) = await RunAsync("outline", TestPaths.ChilloutDll, "--namespace", "Nope");

        Assert.Equal(1, unknownType);
        Assert.Contains("The type Countri was not found in Akov.Chillout", typeError);
        Assert.Equal(1, unknownAccess);
        Assert.Contains("Unknown access level 'everything'", accessError);
        Assert.Equal(1, unknownNamespace);
        Assert.Contains("Available: Akov.Chillout.Traveling.Models, Akov.Chillout.Traveling.Services", namespaceError);
    }
}
