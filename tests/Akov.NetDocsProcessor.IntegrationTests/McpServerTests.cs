using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;

namespace Akov.NetDocsProcessor.IntegrationTests;

/// <summary>
/// Starts the tool as a separate process and talks to it over stdio with the client of the official MCP SDK.
/// </summary>
public class McpServerTests
{
    private static async Task<McpClient> ConnectAsync()
    {
        var transport = new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "netdocs",
            Command = "dotnet",
            Arguments = [TestPaths.ToolDll, "mcp"]
        });

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        return await McpClient.CreateAsync(transport, cancellationToken: timeout.Token);
    }

    private static string Text(CallToolResult result)
        => string.Concat(result.Content.OfType<TextContentBlock>().Select(block => block.Text)).ReplaceLineEndings("\n");

    [Fact]
    public async Task Server_ListsTheTools()
    {
        await using var client = await ConnectAsync();

        var tools = await client.ListToolsAsync();

        Assert.Equal(
            new[] { "describe_assembly", "describe_type", "diff_api", "find_documentation_gaps", "search_api" },
            tools.Select(t => t.Name).Order());
        Assert.All(tools, tool => Assert.False(string.IsNullOrWhiteSpace(tool.Description)));
        Assert.Contains("\"assembly\"", tools.Single(t => t.Name == "describe_type").JsonSchema.GetRawText());
    }

    [Fact]
    public async Task Server_AnswersTheToolCalls()
    {
        await using var client = await ConnectAsync();

        var outline = await client.CallToolAsync("describe_assembly", new Dictionary<string, object?>
        {
            ["assembly"] = TestPaths.ChilloutDll,
            ["namespace"] = "Akov.Chillout.Traveling.Services"
        });
        var type = await client.CallToolAsync("describe_type", new Dictionary<string, object?>
        {
            ["assembly"] = TestPaths.ChilloutDll,
            ["type"] = "Country"
        });
        var search = await client.CallToolAsync("search_api", new Dictionary<string, object?>
        {
            ["assembly"] = TestPaths.ChilloutDll,
            ["text"] = "greeting"
        });
        var diff = await client.CallToolAsync("diff_api", new Dictionary<string, object?>
        {
            ["oldAssembly"] = TestPaths.ChilloutDll,
            ["newAssembly"] = TestPaths.ChilloutDll
        });
        var gaps = await client.CallToolAsync("find_documentation_gaps", new Dictionary<string, object?>
        {
            ["assembly"] = TestPaths.ChilloutDll
        });

        Assert.Contains("public string GetAwesomeGreeting(string name);", Text(outline));
        Assert.DoesNotContain("public class Country", Text(outline));
        Assert.StartsWith("# Country (class)", Text(type));
        Assert.Contains("1 match(es) for 'greeting'", Text(search));
        Assert.Contains("No API changes.", Text(diff));
        Assert.StartsWith("# Documentation coverage: Akov.Chillout", Text(gaps));
        Assert.NotEqual(true, outline.IsError);
    }

    [Fact]
    public async Task Server_ExplainsAWrongInput()
    {
        await using var client = await ConnectAsync();

        var result = await client.CallToolAsync("describe_type", new Dictionary<string, object?>
        {
            ["assembly"] = TestPaths.ChilloutDll,
            ["type"] = "Countri"
        });

        Assert.Equal("Error: The type Countri was not found in Akov.Chillout.", Text(result));
    }
}
