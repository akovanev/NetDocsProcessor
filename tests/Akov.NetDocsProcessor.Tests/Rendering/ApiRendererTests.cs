using System.Text.Json;
using Akov.NetDocsProcessor.Rendering;
using Akov.NetDocsProcessor.Tests.Helpers;

namespace Akov.NetDocsProcessor.Tests.Rendering;

public class ApiRendererTests
{
    private const string Source = """
        using System;

        [assembly: System.Reflection.AssemblyVersion("1.2.3.0")]

        namespace Shop
        {
            /// <summary>
            /// An order of a customer.
            /// <para>The second paragraph is not a part of the outline.</para>
            /// </summary>
            /// <remarks>Orders are immutable after the payment.</remarks>
            public class Order : IDisposable
            {
                /// <summary>The maximum number of lines.</summary>
                public const int MaxLines = 100;

                /// <summary>Creates an order.</summary>
                /// <param name="customer">The customer name.</param>
                public Order(string customer) { }

                /// <summary>The order total.</summary>
                public decimal Total { get; private set; }

                /// <summary>Adds a line.</summary>
                /// <param name="product">The product code.</param>
                /// <param name="quantity">The number of items.</param>
                /// <returns>The line number.</returns>
                /// <exception cref="ArgumentException">The quantity is not positive.</exception>
                /// <example>
                /// <code>
                /// order.Add("tea", 2);
                /// </code>
                /// </example>
                public int Add(string product, int quantity = 1) => 0;

                /// <summary>Pays the order.</summary>
                [Obsolete("Use \"Checkout\" instead.")]
                public void Pay() { }

                public void Dispose() { }
            }

            /// <summary>The order state.</summary>
            public enum State { New, Paid }

            /// <summary>The priority.</summary>
            public enum Priority
            {
                /// <summary>Handled last.</summary>
                Low,
                /// <summary>Handled first.</summary>
                High
            }

            /// <summary>Notifies about an order.</summary>
            public delegate void OrderHandler(Order order);

            public class Empty { private Empty() { } }
        }

        namespace Shop.Internal
        {
            public class Helper { public void Run() { } }
        }
        """;

    [Fact]
    public void ToOutline_WritesDeclarationsWithOneLineSummaries()
    {
        using var assembly = TestAssembly.Compile(Source);

        string outline = assembly.Describe().ToOutline();

        Assert.Equal(
            """
            // TestLibrary 1.2.3.0

            namespace Shop
            {
                public class Empty { }

                /// An order of a customer.
                public class Order : IDisposable
                {
                    /// The maximum number of lines.
                    public const int MaxLines = 100;
                    /// Creates an order.
                    public Order(string customer);
                    /// The order total.
                    public decimal Total { get; }
                    /// Adds a line.
                    public int Add(string product, int quantity = 1);
                    /// Pays the order.
                    [Obsolete("Use \"Checkout\" instead.")]
                    public void Pay();
                    public void Dispose();
                }

                /// Notifies about an order.
                public delegate void OrderHandler(Order order);

                /// The priority.
                public enum Priority
                {
                    /// Handled last.
                    Low = 0,
                    /// Handled first.
                    High = 1,
                }

                /// The order state.
                public enum State { New = 0, Paid = 1 }
            }

            namespace Shop.Internal
            {
                public class Helper
                {
                    public Helper();
                    public void Run();
                }
            }

            """.ReplaceLineEndings("\n"),
            outline);
    }

    [Fact]
    public void ToOutline_WithoutSummariesAndMembers_IsShorter()
    {
        using var assembly = TestAssembly.Compile(Source);
        var description = assembly.Describe();

        string noSummaries = description.ToOutline(new OutlineOptions { IncludeSummaries = false });
        string typesOnly = description.ToOutline(new OutlineOptions { IncludeMembers = false });

        Assert.DoesNotContain("///", noSummaries);
        Assert.Contains("public enum Priority { Low = 0, High = 1 }", noSummaries);
        Assert.Contains("    public class Order : IDisposable;\n", typesOnly);
        Assert.DoesNotContain("MaxLines", typesOnly);
    }

    [Fact]
    public void ToOutline_TypeFilterAndSummaryLength_AreApplied()
    {
        using var assembly = TestAssembly.Compile(Source);
        var description = assembly.Describe();

        string outline = description.ToOutline(new OutlineOptions
        {
            TypeFilter = type => type.Name == "Order",
            MaxSummaryLength = 12
        });

        Assert.Contains("/// An order of…", outline);
        Assert.DoesNotContain("namespace Shop.Internal", outline);
        Assert.DoesNotContain("enum", outline);
    }

    [Fact]
    public void ToOutline_OfType_HasNoNamespace()
    {
        using var assembly = TestAssembly.Compile(Source);

        string outline = assembly.Describe().Type("State").ToOutline();

        Assert.Equal("/// The order state.\npublic enum State { New = 0, Paid = 1 }\n", outline);
    }

    [Fact]
    public void ToMarkdown_OfType_HasAllTheDetails()
    {
        using var assembly = TestAssembly.Compile(Source);

        string markdown = assembly.Describe().Type("Order").ToMarkdown();

        Assert.StartsWith("# Order (class)\n\nNamespace: `Shop`\n\n```csharp\npublic class Order : IDisposable\n```\n", markdown);
        Assert.Contains("An order of a customer.\n\nThe second paragraph is not a part of the outline.", markdown);
        Assert.Contains("**Remarks:** Orders are immutable after the payment.", markdown);
        Assert.Contains("## Constructors\n\n- `public Order(string customer)`: Creates an order.\n  - `customer`: The customer name.\n", markdown);
        Assert.Contains(
            "- `public int Add(string product, int quantity = 1)`: Adds a line.\n" +
            "  - `product`: The product code.\n" +
            "  - `quantity`: The number of items.\n" +
            "  - Returns: The line number.\n" +
            "  - Throws `ArgumentException`: The quantity is not positive.\n",
            markdown);
        Assert.Contains("  ```csharp\n  order.Add(\"tea\", 2);\n  ```", markdown);
        Assert.Contains("- `public void Pay()`: Pays the order.\n  - **Obsolete**: Use \"Checkout\" instead.\n", markdown);
        Assert.DoesNotContain("\n\n\n", markdown);
    }

    [Fact]
    public void ToMarkdown_OfAssembly_HasASectionPerType()
    {
        using var assembly = TestAssembly.Compile(Source);

        string markdown = assembly.Describe().ToMarkdown();

        Assert.StartsWith("# TestLibrary 1.2.3.0\n", markdown);
        Assert.Contains("\n## Order (class)\n", markdown);
        Assert.Contains("\n## Priority (enum)\n", markdown);
        Assert.Contains("- `Low = 0`: Handled last.\n", markdown);
        Assert.Contains("\n### Methods\n", markdown);
    }

    [Fact]
    public void ToJson_IsCompactAndValid()
    {
        using var assembly = TestAssembly.Compile(Source);

        string json = assembly.Describe().ToJson();
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        Assert.Equal("TestLibrary", root.GetProperty("name").GetString());
        Assert.True(root.GetProperty("hasXmlDocumentation").GetBoolean());

        var order = root.GetProperty("namespaces").EnumerateArray()
            .Single(n => n.GetProperty("name").GetString() == "Shop")
            .GetProperty("types").EnumerateArray()
            .Single(t => t.GetProperty("name").GetString() == "Order");

        Assert.Equal("Class", order.GetProperty("elementType").GetString());
        Assert.Equal("public class Order : IDisposable", order.GetProperty("signature").GetString());
        Assert.Equal("IDisposable", order.GetProperty("interfaces")[0].GetString());

        var add = order.GetProperty("methods").EnumerateArray().First();
        Assert.Equal("Method", add.GetProperty("memberType").GetString());
        Assert.Equal("Public", add.GetProperty("payloadInfo").GetProperty("accessLevel").GetString());
        Assert.Equal("int", add.GetProperty("parameters")[1].GetProperty("type").GetString());
        Assert.Equal("1", add.GetProperty("parameters")[1].GetProperty("defaultValue").GetString());
        Assert.True(add.GetProperty("parameters")[1].GetProperty("isOptional").GetBoolean());

        // Empty lists, nulls, false flags and the back references are not written.
        Assert.False(order.TryGetProperty("events", out _));
        Assert.False(order.TryGetProperty("baseType", out _));
        Assert.False(order.TryGetProperty("isObsolete", out _));
        Assert.False(order.TryGetProperty("namespace", out _));
        Assert.False(add.TryGetProperty("parent", out _));
        Assert.False(add.GetProperty("parameters")[0].TryGetProperty("isOptional", out _));
        Assert.DoesNotContain("\\u003C", json);
    }

    [Fact]
    public void ToJson_OfType_CanBeNotIndented()
    {
        using var assembly = TestAssembly.Compile(Source);

        string json = assembly.Describe().Type("State").ToJson(indented: false);

        Assert.DoesNotContain("\n", json);
        Assert.Equal("Enum", JsonDocument.Parse(json).RootElement.GetProperty("elementType").GetString());
    }
}
