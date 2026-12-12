using Akov.NetDocsProcessor.Input;
using Akov.NetDocsProcessor.Tests.Helpers;

namespace Akov.NetDocsProcessor.Tests.Xml;

public class XmlCommentsTests
{
    private const string Documented = """
        using System;
        using System.Collections.Generic;

        namespace Lib
        {
            /// <summary>
            /// Stores <typeparamref name="T"/> items. See <see cref="Clear"/>,
            /// <see cref="Dictionary{TKey,TValue}"/> and <see cref="string.Format(string,object)"/>.
            /// <para>The second paragraph with <c>inline code</c>, <see langword="null"/>
            /// and a <see href="https://example.com">link</see>.</para>
            /// </summary>
            /// <typeparam name="T">The item type.</typeparam>
            /// <remarks>
            /// Supported modes:
            /// <list type="bullet">
            /// <item><term>Fast</term><description>Keeps everything in memory.</description></item>
            /// <item><description>Only a description.</description></item>
            /// </list>
            /// </remarks>
            /// <example>
            /// Create and fill:
            /// <code>
            /// var store = new Store&lt;int&gt;();
            /// if (store.Add(1))
            /// {
            ///     store.Clear();
            /// }
            /// </code>
            /// </example>
            /// <seealso cref="Other"/>
            /// <seealso href="https://example.com/docs">The guide</seealso>
            public class Store<T>
            {
                /// <summary>Adds the <paramref name="item"/>.</summary>
                /// <param name="item">The item to add.</param>
                /// <param name="replace">Whether an existing item is replaced.</param>
                /// <typeparam name="TKey">The key type.</typeparam>
                /// <returns><see langword="true"/> when the item was added.</returns>
                /// <exception cref="ArgumentNullException">The item is null.</exception>
                /// <exception cref="Other">The store is closed.</exception>
                /// <seealso cref="Clear"/>
                public bool Add<TKey>(T item, bool replace = false) => true;

                /// <summary>Removes everything.</summary>
                public void Clear() { }

                /// <summary>The number of items.</summary>
                /// <value>Zero for an empty store.</value>
                public int Count { get; }

                /// <summary>
                /// Steps:
                /// <list type="number">
                /// <item>Open.</item>
                /// <item>Read.</item>
                /// </list>
                /// Modes:
                /// <list type="table">
                /// <listheader><term>Mode</term><description>Meaning</description></listheader>
                /// <item><term>A</term><description>First.</description></item>
                /// </list>
                /// </summary>
                public void Lists() { }

                public void Undocumented(int value) { }
            }

            /// <summary>Another type.</summary>
            public class Other : Exception { }
        }
        """;

    [Fact]
    public void Summary_IsRenderedAsMarkdown()
    {
        using var assembly = TestAssembly.Compile(Documented);

        var store = assembly.Describe().Type("Store");

        Assert.Equal(
            "Stores `T` items. See `Store<T>.Clear`, `Dictionary` and `String.Format`.\n\n" +
            "The second paragraph with `inline code`, `null` and a [link](https://example.com).",
            store.Summary);
    }

    [Fact]
    public void Remarks_ListIsRenderedAsMarkdownList()
    {
        using var assembly = TestAssembly.Compile(Documented);

        var store = assembly.Describe().Type("Store");

        Assert.Equal(
            "Supported modes:\n\n- **Fast**: Keeps everything in memory.\n- Only a description.",
            store.Remarks);
    }

    [Fact]
    public void Example_CodeIsRenderedAsFencedBlock_WithIndentationKept()
    {
        using var assembly = TestAssembly.Compile(Documented);

        var store = assembly.Describe().Type("Store");

        Assert.Equal(
            "Create and fill:\n\n```csharp\nvar store = new Store<int>();\nif (store.Add(1))\n{\n    store.Clear();\n}\n```",
            store.Example);
    }

    [Fact]
    public void NumberedAndTableLists_AreRendered()
    {
        using var assembly = TestAssembly.Compile(Documented);

        var lists = assembly.Describe().Type("Store").Member("Lists");

        Assert.Equal(
            "Steps:\n\n1. Open.\n2. Read.\n\nModes:\n\n| Mode | Meaning |\n| --- | --- |\n| A | First. |",
            lists.Summary);
    }

    [Fact]
    public void PlainText_HasNoMarkup()
    {
        using var assembly = TestAssembly.Compile(Documented);

        var store = assembly.Describe(textFormat: DocTextFormat.PlainText).Type("Store");

        Assert.Equal(
            "Stores T items. See Store<T>.Clear, Dictionary and String.Format.\n\n" +
            "The second paragraph with inline code, null and a link (https://example.com).",
            store.Summary);
        Assert.Equal("Supported modes:\n\n- Fast: Keeps everything in memory.\n- Only a description.", store.Remarks);
        Assert.Contains("    var store = new Store<int>();", store.Example);
        Assert.DoesNotContain("```", store.Example);
    }

    [Fact]
    public void Xml_ReturnsRawInnerXml()
    {
        using var assembly = TestAssembly.Compile(Documented);

        var add = assembly.Describe(textFormat: DocTextFormat.Xml).Type("Store").Member("Add");

        Assert.Equal("Adds the <paramref name=\"item\" />.", add.Summary);
        Assert.Equal("<see langword=\"true\" /> when the item was added.", add.Returns);
    }

    [Fact]
    public void Member_TagsAreAppliedToTheModel()
    {
        using var assembly = TestAssembly.Compile(Documented);
        var store = assembly.Describe().Type("Store");

        var add = store.Member("Add");
        var count = store.Member("Count");

        Assert.Equal("Adds the `item`.", add.Summary);
        Assert.Equal(new[] { "The item to add.", "Whether an existing item is replaced." }, add.Parameters.Select(p => p.Text));
        Assert.Equal(new[] { "T", "bool" }, add.Parameters.Select(p => p.Type));
        Assert.Equal("The key type.", Assert.Single(add.TypeParameters).Text);
        Assert.Equal("`true` when the item was added.", add.Returns);
        Assert.Equal("Zero for an empty store.", count.Value);
        Assert.Equal("The item type.", Assert.Single(store.TypeParameters).Text);
    }

    [Fact]
    public void Exceptions_HaveTypeNameReferenceAndText()
    {
        using var assembly = TestAssembly.Compile(Documented);

        var exceptions = assembly.Describe().Type("Store").Member("Add").Exceptions;

        Assert.Equal(new[] { "ArgumentNullException", "Other" }, exceptions.Select(e => e.Type));
        Assert.Equal(new[] { "T:System.ArgumentNullException", "T:Lib.Other" }, exceptions.Select(e => e.Reference));
        Assert.Equal(new[] { "The item is null.", "The store is closed." }, exceptions.Select(e => e.Text));
    }

    [Fact]
    public void SeeAlso_IsCopiedWithUrls()
    {
        using var assembly = TestAssembly.Compile(Documented);
        var store = assembly.Describe().Type("Store");

        Assert.Collection(
            store.SeeAlso,
            reference =>
            {
                Assert.Equal("Other", reference.DisplayName);
                Assert.Equal("T:Lib.Other", reference.CommentId);
                Assert.Equal("Lib/Other", reference.Url);
            },
            reference =>
            {
                Assert.Equal("The guide", reference.DisplayName);
                Assert.Null(reference.CommentId);
                Assert.Equal("https://example.com/docs", reference.Url);
            });

        var memberReference = Assert.Single(store.Member("Add").SeeAlso);
        Assert.Equal("Store<T>.Clear", memberReference.DisplayName);
        Assert.Equal("Lib/Store`1/methods/clear", memberReference.Url);
    }

    [Fact]
    public void Undocumented_HasNoTexts()
    {
        using var assembly = TestAssembly.Compile(Documented);

        var member = assembly.Describe().Type("Store").Member("Undocumented");

        Assert.Null(member.Summary);
        Assert.Null(Assert.Single(member.Parameters).Text);
        Assert.Empty(member.SeeAlso);
        Assert.Empty(member.Exceptions);
    }

    [Fact]
    public void EmptyTags_AreNull()
    {
        using var assembly = TestAssembly.Compile("""
            namespace Lib
            {
                /// <summary>  </summary>
                public class Empty
                {
                    /// <summary>Runs.</summary>
                    /// <param name="value"></param>
                    public void Run(int value) { }
                }
            }
            """);

        var type = assembly.Describe().Type("Empty");

        Assert.Null(type.Summary);
        Assert.Null(Assert.Single(type.Member("Run").Parameters).Text);
    }

    [Fact]
    public void RecordParameters_BecomeThePropertySummaries()
    {
        using var assembly = TestAssembly.Compile("""
            namespace Lib
            {
                /// <summary>A person.</summary>
                /// <param name="Name">The full name.</param>
                /// <param name="Age">The age in years.</param>
                public record Person(string Name, int Age)
                {
                    /// <summary>The age, documented explicitly.</summary>
                    public int Age { get; init; } = Age;
                }
            }
            """);

        var person = assembly.Describe().Type("Person");

        Assert.Equal("The full name.", person.Member("Name").Summary);
        Assert.Equal("The age, documented explicitly.", person.Member("Age").Summary);
    }

    [Fact]
    public void EnumMembers_AndDelegates_AreDocumented()
    {
        using var assembly = TestAssembly.Compile("""
            namespace Lib
            {
                /// <summary>The level.</summary>
                public enum Level
                {
                    /// <summary>Nothing.</summary>
                    None,
                    High
                }

                /// <summary>Handles a value.</summary>
                /// <param name="value">The value.</param>
                /// <returns>The result.</returns>
                public delegate string Handler(int value);
            }
            """);

        var description = assembly.Describe();
        var handler = description.Type("Handler");

        Assert.Equal(new[] { "Nothing.", null }, description.Type("Level").EnumMembers.Select(m => m.Summary));
        Assert.Equal("The value.", Assert.Single(handler.Parameters).Text);
        Assert.Equal("The result.", handler.Returns);
    }
}
