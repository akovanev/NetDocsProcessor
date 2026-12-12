# NetDocsProcessor

[![](https://img.shields.io/badge/.NET-Standard%202.1%20%7C%206.0%20%7C%208.0%20%7C%209.0%20%7C%2010.0%20%7C%2011.0-blueviolet)](https://dotnet.microsoft.com/en-us/download/dotnet) [![](https://img.shields.io/nuget/v/Akov.NetDocsProcessor?label=library)](https://www.nuget.org/packages/Akov.NetDocsProcessor/) [![](https://img.shields.io/nuget/v/Akov.NetDocsProcessor.Tool?label=tool)](https://www.nuget.org/packages/Akov.NetDocsProcessor.Tool/)

[Change log](https://github.com/akovanev/NetDocsProcessor/blob/main/CHANGELOG.md)

**Give your AI agent the real API of a .NET library instead of a guess.**

NetDocsProcessor reads a compiled assembly and its XML documentation and returns them in forms that fit into the context of a language model:

* **A compact C# outline** of every type and member, with one-line summaries.
* **Full Markdown for one type**: parameters, return values, exceptions, remarks and examples.
* **An API diff** between two versions, with the breaking changes first.
* **A documentation-gap report**: what is undocumented, ready to be drafted.

It works on a compiled .NET DLL or a NuGet package from the local cache, no source code needed. The assembly is read as metadata only, so it is never loaded or executed. Use it as an MCP server, a command line tool or a library.

## For AI agents: the `netdocs` tool

```
dotnet tool install -g Akov.NetDocsProcessor.Tool
```

The tool needs the .NET 10 runtime or a newer one.

Run it as an [MCP](https://modelcontextprotocol.io/) server, for example in Claude Code:

```
claude mcp add netdocs -- netdocs mcp
```

or in any client that takes a JSON configuration:

```json
{ "mcpServers": { "netdocs": { "command": "netdocs", "args": ["mcp"] } } }
```

The agent gets five tools: `describe_assembly`, `describe_type`, `search_api`, `diff_api` and `find_documentation_gaps`.

The same commands work in a terminal. An assembly is a path to a dll, or the id of a NuGet package from the local packages folder:

```
netdocs outline Newtonsoft.Json --namespace Newtonsoft.Json.Linq
netdocs type MyLib.dll OrderService
netdocs search MyLib.dll timeout
netdocs diff Newtonsoft.Json@12.0.3 Newtonsoft.Json@13.0.3 --fail-on-breaking
netdocs gaps MyLib.dll --fail-under 90
```

`netdocs outline` prints the API the way it is declared:

```csharp
namespace Akov.Chillout.Traveling.Models
{
    /// The country.
    public class Country
    {
        /// Creates a new country.
        public Country(string name, CountryType countryType);
        /// The country name.
        public string? Name { get; }
        /// Returns country types.
        public List<CountryType>? GetCountryTypes(List<CountryType>? types, CountryType? type);
    }

    /// The country type.
    public enum CountryType
    {
        /// Safe for traveling.
        Safe = 0,
        Dangerous = 1,
    }
}
```

Run `netdocs --help` for all the commands and options.

## As a library

Unlike many libraries that produce output in predetermined HTML or Markdown formats, the NetDocsProcessor API gives you the data of an assembly and its XML file, so you decide how to present it.

```csharp
AssemblyDescription assembly = new DocsProcessorApi().Describe(
    new AssemblyPaths("path_to_dll.dll", "path_to_xml.xml"),
    new GenerationSettings { AccessLevel = AccessLevel.Protected });

string outline = assembly.ToOutline();                      // compact C# outline
string details = assembly.FindTypes("Country")[0].ToMarkdown();
string json = assembly.ToJson();

ApiDiffResult changes = ApiDiff.Compare(oldAssembly, assembly);
DocumentationCoverageReport gaps = DocumentationCoverage.Analyze(assembly);
```

Every type and member has:

* the declaration as it is written in C# (`Signature`) and the stable documentation comment id (`CommentId`);
* parameters with types, modifiers and default values, generic constraints, base type, interfaces and attributes, all taken from the metadata, so they exist for undocumented members too;
* the texts of the XML tags as Markdown, plain text or raw XML (`GenerationSettings.TextFormat`);
* a relative page url, if you generate a documentation site.

The XML file is optional: `new AssemblyPaths("path_to_dll.dll")` takes it from the same folder when it is there.

The [demo](https://github.com/akovanev/NetDocsProcessor/blob/main/demo/Akov.Chillout.Demo/Program.cs) generates Markdown pages and the outline for a sample library.

### The list of supported xml tags

* `<example>`
* `<exception>`
* `<include>`
* `<inheritdoc>`, with and without `cref`
* `<remarks>`
* `<returns>`
* `<param>`
* `<seealso>`
* `<summary>`
* `<typeparam>`
* `<value>`

The inner tags `<see>`, `<paramref>`, `<typeparamref>`, `<c>`, `<code>`, `<para>`, `<list>`, `<b>`, `<i>`, `<a>` and `<br>` are rendered inside any of them.

`<inheritdoc>` takes the documentation from the same XML file. Comments inherited from another assembly, for example from an interface of the framework, are not resolved; the gap report counts such members separately instead of reporting them as undocumented.

When two NuGet packages are compared, `netdocs diff` takes the newest target framework that both of them have. A member that was moved to a base type is reported as removed.

## Upgrading from 1.x

Version 2.0.0 has breaking changes. They are listed with the replacements in the [change log](https://github.com/akovanev/NetDocsProcessor/blob/main/CHANGELOG.md).
