using System.Text.RegularExpressions;
using Akov.Chillout.Demo.Generation;
using Akov.NetDocsProcessor.Analysis;
using Akov.NetDocsProcessor.Api;
using Akov.NetDocsProcessor.Common;
using Akov.NetDocsProcessor.Input;
using Akov.NetDocsProcessor.Output;
using Akov.NetDocsProcessor.Rendering;

namespace Akov.NetDocsProcessor.IntegrationTests;

/// <summary>
/// The tests against the demo assembly that is built by the regular compiler with its xml documentation.
/// </summary>
public class ChilloutTests
{
    private static readonly AssemblyDescription Assembly = new DocsProcessorApi().Describe(
        TestPaths.Chillout,
        new GenerationSettings { AccessLevel = AccessLevel.Protected });

    [Fact]
    public void ObtainDocumentation_SmokeTest()
    {
        var namespaces = new DocsProcessorApi().ObtainDocumentation(
            TestPaths.Chillout,
            new GenerationSettings { AccessLevel = AccessLevel.Protected }).ToList();

        Assert.Equal(
            new[] { "Akov.Chillout.Traveling.Models", "Akov.Chillout.Traveling.Services" },
            namespaces.Select(n => n.Name));

        foreach (var type in namespaces.SelectMany(n => n.Types))
        {
            Assert.False(string.IsNullOrEmpty(type.Summary), type.FullName);

            foreach (var member in type.Members)
            {
                // The parameterless constructors without comments are intentional.
                if (member.MemberType == MemberType.Constructor && member.Parameters.Count == 0
                    && type.Name is "TravelSearchParameters`1" or "GoServiceBase`1") continue;

                Assert.False(string.IsNullOrEmpty(member.Summary), member.CommentId);
            }
        }
    }

    [Fact]
    public void Describe_KeepsTheCommentIdsAndUrlsOfVersion1()
    {
        var urls = new Dictionary<string, string>();
        foreach (var type in Assembly.Types)
        {
            urls[type.CommentId] = type.Self.Url;
            foreach (var member in type.Members) urls[member.CommentId] = member.Self.Url;
            foreach (var member in type.EnumMembers) urls[member.CommentId] = string.Empty;
        }

        string[] baseline = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Baseline", "v1.0.7.txt"));

        Assert.Equal(50, baseline.Length);
        foreach (string line in baseline)
        {
            string[] parts = line.Split('|');
            Assert.True(urls.TryGetValue(parts[0], out string? url), $"{parts[0]} is missing");
            Assert.Equal(parts[1], url);
        }
    }

    [Fact]
    public void Describe_ReadsTheAssemblyBuiltByTheSdk()
    {
        Assert.Equal("Akov.Chillout", Assembly.Name);
        Assert.Equal("1.0.0", Assembly.Version);
        Assert.Equal(".NETCoreApp,Version=v10.0", Assembly.TargetFramework);
        Assert.True(Assembly.HasXmlDocumentation);
    }

    [Fact]
    public void Describe_ResolvesInheritDocOfTheDemo()
    {
        var method = Assert.Single(
            Assert.Single(Assembly.FindTypes("GoServiceBase")).Methods, m => m.Name == "AddCountryToVisitedList");

        Assert.Equal("The interface method for adding to the visited list. Preferable for using.", method.Summary);
        Assert.Equal(new[] { "The traveler.", "The country." }, method.Parameters.Select(p => p.Text));
        Assert.Equal(new[] { "TTraveler", "Country" }, method.Parameters.Select(p => p.Type));
    }

    [Fact]
    public void Describe_ReadsIncludedExamplesAttributesAndObsoleteMembers()
    {
        var service = Assert.Single(Assembly.FindTypes("GoCrazyTravelerService"));
        var collection = Assert.Single(service.Properties, p => p.Name == "Collection");
        var remove = Assert.Single(service.Methods, m => m.Name == "RemoveTraveler");

        Assert.Equal("The collection of crazy travelers.", collection.Summary);
        Assert.Equal(
            "```csharp\nvar service = new GoCrazyTravelerService();\nservice.Collection = default!;\n```\n\n" +
            "The collection should not be null.",
            collection.Example);
        Assert.Equal("[JsonPropertyName(\"crazyCollection\")]", Assert.Single(collection.Attributes).Text);
        Assert.Equal("GoServiceBase<CrazyTraveler>", service.BaseType);

        Assert.True(remove.IsObsolete);
        Assert.Equal("Travelers are never removed.", remove.ObsoleteMessage);
        Assert.Equal("Removes a traveler added with `GoCrazyTravelerService.AddTraveler`.", remove.Summary);
        Assert.Equal("`true` if the traveler was removed.", remove.Returns);
        Assert.Equal("Traveling.Models/VisitedList", Assert.Single(remove.SeeAlso).Url);
    }

    [Fact]
    public void ToOutline_OfTheDemo_ContainsTheRealDeclarations()
    {
        string outline = Assembly.ToOutline();

        Assert.StartsWith("// Akov.Chillout 1.0.0 (.NETCoreApp,Version=v10.0)\n", outline);
        Assert.Contains("    public abstract class GoServiceBase<TTraveler> : IGoService<TTraveler> where TTraveler : Traveler\n", outline);
        Assert.Contains("        public List<CountryType>? GetCountryTypes(List<CountryType>? types, CountryType? type);\n", outline);
        Assert.Contains("        [Obsolete(\"Travelers are never removed.\")]\n        public bool RemoveTraveler(string lastName);\n", outline);
        Assert.Contains("        public string FirstName { get; init; }\n", outline);
    }

    [Fact]
    public void Coverage_OfTheDemo_FindsTheIntentionalGaps()
    {
        var report = DocumentationCoverage.Analyze(Assembly);

        Assert.Contains(report.Gaps, g => g.Signature == "CountryType.Dangerous" && g.Missing.SequenceEqual(new[] { "summary" }));
        Assert.Contains(report.Gaps, g => g.CommentId.EndsWith("VisitedList.#ctor(Akov.Chillout.Traveling.Models.Traveler)")
                                          && g.Missing.SequenceEqual(new[] { "param:traveler" }));
        Assert.InRange(report.Percent, 50, 99);
    }

    [Fact]
    public void Demo_WritesEveryPage_AndAllTheLinksPointToExistingFiles()
    {
        string folder = Directory.CreateTempSubdirectory("netdocs-demo").FullName;
        try
        {
            int count = DocsFileGenerator.Run(folder, TestPaths.Chillout);

            var files = Directory.GetFiles(folder, "*", SearchOption.AllDirectories);
            int expected = 2 + Assembly.Namespaces.Count + Assembly.Types.Count() + Assembly.Types.Sum(t => t.Members.Count());

            Assert.Equal(expected, count);
            Assert.Equal(expected, files.Length);
            Assert.Contains(Path.Combine(folder, DocsFileGenerator.OutlineFileName), files);
            Assert.Contains(
                Path.Combine(folder, "Traveling.Services", "GoServiceBase`1", "methods", "printtraveler-1-ttraveler-toutput-int32.md"),
                files);

            int links = 0;
            foreach (string file in files.Where(f => f.EndsWith(".md", StringComparison.Ordinal)))
            {
                foreach (Match match in Regex.Matches(File.ReadAllText(file), @"\]\(\./([^)]+)\)"))
                {
                    string target = Path.GetFullPath(Path.Combine(
                        Path.GetDirectoryName(file)!, Uri.UnescapeDataString(match.Groups[1].Value)));
                    Assert.True(File.Exists(target), $"{file} links to the missing {target}");
                    links++;
                }
            }

            Assert.True(links > 100, $"Only {links} links were found.");
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }
}
