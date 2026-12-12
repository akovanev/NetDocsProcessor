using Akov.NetDocsProcessor.Analysis;
using Akov.NetDocsProcessor.Tests.Helpers;

namespace Akov.NetDocsProcessor.Tests.Analysis;

public class DocumentationCoverageTests
{
    private const string Source = """
        using System.Threading.Tasks;

        namespace Lib
        {
            /// <summary>Fully documented.</summary>
            /// <typeparam name="T">The item.</typeparam>
            public class Good<T>
            {
                /// <summary>Creates.</summary>
                /// <param name="name">The name.</param>
                public Good(string name) { }

                /// <summary>Gets.</summary>
                /// <param name="index">The index.</param>
                /// <returns>The item.</returns>
                public T? Get(int index) => default;

                /// <summary>Saves.</summary>
                public Task SaveAsync() => Task.CompletedTask;

                /// <summary>The size.</summary>
                public int Size { get; }
            }

            public class Bad<T>
            {
                public Bad() { }

                /// <summary>Converts.</summary>
                /// <param name="value">The value.</param>
                public TOut Convert<TOut>(T value, int flags) => default!;

                public int Size { get; }
            }

            /// <summary>The level.</summary>
            public enum Level
            {
                /// <summary>Low.</summary>
                Low,
                High
            }

            /// <summary>Handles.</summary>
            public delegate int Handler(string text);

            /// <inheritdoc />
            public class Derived : Good<int>
            {
                /// <inheritdoc />
                public Derived(string name) : base(name) { }
            }
        }
        """;

    [Fact]
    public void Analyze_ListsTheGaps()
    {
        using var assembly = TestAssembly.Compile(Source);

        var report = DocumentationCoverage.Analyze(assembly.Describe());

        Assert.Collection(
            report.Gaps,
            gap =>
            {
                Assert.Equal("T:Lib.Bad`1", gap.CommentId);
                Assert.Equal(new[] { "summary", "typeparam:T" }, gap.Missing);
                Assert.Equal("Lib.Bad<T>", gap.Type);
            },
            gap =>
            {
                Assert.Equal("public int Size { get; }", gap.Signature);
                Assert.Equal(new[] { "summary" }, gap.Missing);
            },
            gap =>
            {
                Assert.Equal("public TOut Convert<TOut>(T value, int flags)", gap.Signature);
                Assert.Equal(new[] { "typeparam:TOut", "param:flags", "returns" }, gap.Missing);
            },
            gap =>
            {
                Assert.Equal("public delegate int Handler(string text)", gap.Signature);
                Assert.Equal(new[] { "param:text", "returns" }, gap.Missing);
            },
            gap =>
            {
                Assert.Equal("Level.High", gap.Signature);
                Assert.Equal(new[] { "summary" }, gap.Missing);
            });
    }

    [Fact]
    public void Analyze_CountsTheElements_WithoutUndocumentedParameterlessConstructors()
    {
        using var assembly = TestAssembly.Compile(Source);

        var report = DocumentationCoverage.Analyze(assembly.Describe());

        // Good: type + 4 members, Bad: type + 2 members, Level: type + 2 members, Handler, Derived: type + constructor.
        Assert.Equal(14, report.Total);
        Assert.Equal(9, report.Documented);
        Assert.Equal(64.3, report.Percent);
    }

    [Fact]
    public void Analyze_InheritedDocumentation_IsNotAGap()
    {
        using var assembly = TestAssembly.Compile(Source);

        var report = DocumentationCoverage.Analyze(assembly.Describe());

        Assert.DoesNotContain(report.Gaps, g => g.Type == "Lib.Derived");
    }

    [Fact]
    public void Analyze_DocumentationInheritedFromAnotherAssembly_IsNotCheckedAndNotCounted()
    {
        using var assembly = TestAssembly.Compile("""
            using System;
            namespace Lib
            {
                /// <summary>A resource.</summary>
                public class Resource : IDisposable
                {
                    /// <inheritdoc />
                    public void Dispose() { }

                    /// <inheritdoc />
                    public override string ToString() => "resource";

                    /// <inheritdoc cref="Dispose" />
                    public void Close() { }

                    public void Undocumented() { }
                }
            }
            """);

        var description = assembly.Describe();
        var report = DocumentationCoverage.Analyze(description);

        Assert.True(description.Type("Resource").Member("Dispose").HasInheritDoc);
        Assert.Null(description.Type("Resource").Member("Dispose").InheritedDocFrom);
        Assert.False(description.Type("Resource").Member("Undocumented").HasInheritDoc);

        Assert.Equal("public void Undocumented()", Assert.Single(report.Gaps).Signature);
        Assert.Equal(3, report.NotChecked);
        Assert.Equal(2, report.Total);
        Assert.Contains(
            "3 more inherit the documentation from another assembly with inheritdoc and were not checked.",
            report.ToMarkdown());
    }

    [Fact]
    public void Analyze_EmptyAssembly_IsFullyCovered()
    {
        using var assembly = TestAssembly.Compile("internal class Nothing { }");

        var report = DocumentationCoverage.Analyze(assembly.Describe());

        Assert.Equal(0, report.Total);
        Assert.Equal(100, report.Percent);
        Assert.Empty(report.Gaps);
    }

    [Fact]
    public void ToMarkdown_GroupsTheGapsByType()
    {
        using var assembly = TestAssembly.Compile(Source);

        string markdown = DocumentationCoverage.Analyze(assembly.Describe()).ToMarkdown();

        Assert.StartsWith(
            "# Documentation coverage: TestLibrary\n\n9 of 14 elements are fully documented (64.3%).\n", markdown);
        Assert.Contains(
            "\n## Lib.Bad<T>\n\n- `public class Bad<T>`: missing summary, typeparam:T\n" +
            "- `public int Size { get; }`: missing summary\n" +
            "- `public TOut Convert<TOut>(T value, int flags)`: missing typeparam:TOut, param:flags, returns\n",
            markdown);
    }
}
