using Akov.NetDocsProcessor.Analysis;
using Akov.NetDocsProcessor.Input;
using Akov.NetDocsProcessor.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Akov.NetDocsProcessor.Tool;

/// <summary>
/// The command line of the netdocs tool.
/// </summary>
public static class Cli
{
    private const string Help = """
        netdocs - accurate API knowledge of compiled .NET libraries for people and AI agents.

        Usage:
          netdocs outline  <assembly> [--namespace <name>] [--type <name>] [--types-only] [--no-summaries]
          netdocs type     <assembly> <type>
          netdocs search   <assembly> <text>
          netdocs markdown <assembly>
          netdocs json     <assembly> [--type <name>]
          netdocs diff     <old assembly> <new assembly> [--fail-on-breaking]
          netdocs gaps     <assembly> [--fail-under <percent>]
          netdocs mcp

        Commands:
          outline   Compact C# outline of the API: declarations with one-line summaries.
          type      Full documentation of a type as Markdown.
          search    Types and members whose name, declaration or summary contains the text.
          markdown  Full documentation of the whole assembly as Markdown.
          json      The whole model, or a single type, as JSON.
          diff      API changes between two versions, the breaking ones first.
          gaps      Types and members with missing or incomplete xml documentation.
          mcp       Runs as an MCP server over stdio and exposes the commands above as tools.

        <assembly> is a path to a dll, or a NuGet package id with an optional version
        (Newtonsoft.Json, Newtonsoft.Json@13.0.3) taken from the global packages folder.
        Without a version the newest stable one is used. For diff the newest target framework
        that both packages have is compared.
        The assembly is read as metadata only, it is never loaded or executed.

        Options:
          --xml <path>        The xml documentation file, when it is not next to the dll.
          --access <level>    public (default), protected, internal, protectedinternal or private.
                              The default for diff is protected.
          --ref <path>        An assembly or a folder used to resolve the dependencies. Can be repeated.
          --output <file>     Writes the result to the file.
        """;

    private static readonly HashSet<string> Flags = new(StringComparer.Ordinal)
    {
        "--types-only", "--no-summaries", "--fail-on-breaking", "--help", "-h"
    };

    /// <summary>
    /// Runs a command.
    /// </summary>
    /// <param name="args">The command line arguments.</param>
    /// <param name="output">The writer for the result.</param>
    /// <param name="error">The writer for the errors.</param>
    /// <returns>0 on success, 1 on an input error, 2 when a requested check failed.</returns>
    public static async Task<int> RunAsync(string[] args, TextWriter output, TextWriter error)
    {
        try
        {
            if (args.Length == 0 || args[0] is "--help" or "-h" or "help")
            {
                await output.WriteLineAsync(Help);
                return 0;
            }

            if (args[0] == "mcp")
            {
                await RunMcpServerAsync();
                return 0;
            }

            var arguments = Arguments.Parse(args.Skip(1).ToArray());
            if (arguments.Has("--help") || arguments.Has("-h"))
            {
                await output.WriteLineAsync(Help);
                return 0;
            }

            var (text, exitCode) = Execute(args[0], arguments);

            if (arguments.Get("--output") is { } file)
            {
                await File.WriteAllTextAsync(file, text);
                await output.WriteLineAsync($"Written to {file}.");
            }
            else
            {
                await output.WriteAsync(text.EndsWith('\n') ? text : text + "\n");
            }

            return exitCode;
        }
        catch (CliException e)
        {
            await error.WriteLineAsync($"error: {e.Message}");
            return 1;
        }
    }

    private static (string Text, int ExitCode) Execute(string command, Arguments arguments)
    {
        switch (command)
        {
            case "outline":
            {
                var description = Describe(arguments, 0);
                return (ApiQueries.Outline(
                    description,
                    arguments.Get("--namespace"),
                    arguments.Get("--type"),
                    includeMembers: !arguments.Has("--types-only"),
                    includeSummaries: !arguments.Has("--no-summaries")), 0);
            }
            case "type":
                return (ApiQueries.TypeDetails(Describe(arguments, 0), arguments.Positional(1, "type")), 0);
            case "search":
                return (ApiQueries.Search(Describe(arguments, 0), arguments.Positional(1, "text")), 0);
            case "markdown":
                return (Describe(arguments, 0).ToMarkdown(), 0);
            case "json":
            {
                var description = Describe(arguments, 0);
                if (arguments.Get("--type") is not { } type) return (description.ToJson(), 0);

                var types = description.FindTypes(type);
                if (types.Count == 0) throw new CliException($"The type {type} was not found in {description.Name}.");
                return (types.Count == 1 ? types[0].ToJson() : "[" + string.Join(",\n", types.Select(t => t.ToJson())) + "]", 0);
            }
            case "diff":
            {
                var accessLevel = arguments.Get("--access") is null ? AccessLevel.Protected : ParseAccessLevel(arguments);
                var result = ApiQueries.Diff(
                    arguments.Positional(0, "old assembly"),
                    arguments.Positional(1, "new assembly"),
                    accessLevel,
                    arguments.GetAll("--ref"));
                return (result.ToMarkdown(), arguments.Has("--fail-on-breaking") && result.HasBreakingChanges ? 2 : 0);
            }
            case "gaps":
            {
                var report = DocumentationCoverage.Analyze(Describe(arguments, 0));
                int exitCode = 0;
                if (arguments.Get("--fail-under") is { } threshold)
                {
                    if (!double.TryParse(threshold, System.Globalization.NumberStyles.Float,
                            System.Globalization.CultureInfo.InvariantCulture, out double percent))
                        throw new CliException($"'{threshold}' is not a number.");
                    if (report.Percent < percent) exitCode = 2;
                }

                return (report.ToMarkdown(), exitCode);
            }
            default:
                throw new CliException($"Unknown command '{command}'. Run 'netdocs --help' to see the commands.");
        }
    }

    private static Output.AssemblyDescription Describe(Arguments arguments, int position)
        => ApiQueries.Describe(
            arguments.Positional(position, "assembly"),
            ParseAccessLevel(arguments),
            arguments.Get("--xml"),
            arguments.GetAll("--ref"));

    private static AccessLevel ParseAccessLevel(Arguments arguments)
    {
        string? value = arguments.Get("--access");
        if (value is null) return AccessLevel.Public;

        return Enum.TryParse(value, ignoreCase: true, out AccessLevel level) && Enum.IsDefined(level)
            ? level
            : throw new CliException(
                $"Unknown access level '{value}'. Use public, protected, internal, protectedinternal or private.");
    }

    private static async Task RunMcpServerAsync()
    {
        var builder = Host.CreateApplicationBuilder();

        // The standard output belongs to the protocol, so the logs go to the standard error.
        builder.Logging.ClearProviders();
        builder.Logging.AddConsole(options => options.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Logging.SetMinimumLevel(LogLevel.Warning);

        builder.Services
            .AddMcpServer()
            .WithStdioServerTransport()
            .WithTools<NetDocsTools>();

        await builder.Build().RunAsync();
    }

    private sealed class Arguments
    {
        private readonly List<string> _positional = new();
        private readonly List<(string Name, string? Value)> _options = new();

        public static Arguments Parse(string[] args)
        {
            var result = new Arguments();

            for (int index = 0; index < args.Length; index++)
            {
                string arg = args[index];
                if (!arg.StartsWith('-') || arg.Length == 1)
                {
                    result._positional.Add(arg);
                    continue;
                }

                if (Flags.Contains(arg))
                {
                    result._options.Add((arg, null));
                    continue;
                }

                if (index + 1 >= args.Length) throw new CliException($"The option {arg} needs a value.");
                result._options.Add((arg, args[++index]));
            }

            return result;
        }

        public bool Has(string name) => _options.Any(o => o.Name == name);

        public string? Get(string name) => _options.LastOrDefault(o => o.Name == name).Value;

        public List<string> GetAll(string name) => _options.Where(o => o.Name == name && o.Value is not null).Select(o => o.Value!).ToList();

        public string Positional(int index, string name)
            => index < _positional.Count
                ? _positional[index]
                : throw new CliException($"The {name} is not specified. Run 'netdocs --help' to see the usage.");
    }
}
