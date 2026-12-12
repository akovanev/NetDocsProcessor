using Akov.NetDocsProcessor.Tests.Helpers;

namespace Akov.NetDocsProcessor.Tests.Xml;

public class InheritDocTests
{
    private const string Source = """
        using System;

        namespace Lib
        {
            /// <summary>Reads values.</summary>
            /// <remarks>The interface remarks.</remarks>
            public interface IReader
            {
                /// <summary>Reads a value by the key.</summary>
                /// <param name="key">The key of the value.</param>
                /// <returns>The value or null.</returns>
                /// <exception cref="ArgumentException">The key is empty.</exception>
                string? Read(string key);

                /// <summary>The number of values.</summary>
                int Count { get; }

                /// <summary>Raised after a read.</summary>
                event EventHandler Done;
            }

            /// <inheritdoc />
            public abstract class ReaderBase : IReader
            {
                /// <summary>Creates the reader.</summary>
                /// <param name="name">The reader name.</param>
                protected ReaderBase(string name) { }

                /// <inheritdoc />
                public abstract string? Read(string key);

                /// <inheritdoc />
                public int Count => 0;

                /// <inheritdoc />
                public event EventHandler? Done;

                /// <summary>Closes the reader.</summary>
                /// <param name="force">Whether the pending reads are dropped.</param>
                public virtual void Close(bool force) { Done?.Invoke(this, EventArgs.Empty); }
            }

            /// <summary>Reads files.</summary>
            /// <inheritdoc />
            public class FileReader : ReaderBase
            {
                /// <inheritdoc />
                public FileReader(string name) : base(name) { }

                /// <inheritdoc />
                /// <returns>The file content.</returns>
                public override string? Read(string key) => null;

                /// <inheritdoc />
                public override void Close(bool force) { }

                /// <inheritdoc cref="Close(bool)" />
                public void Shutdown(bool force) { }

                /// <inheritdoc cref="IReader.Count" />
                public int Size => 0;
            }

            public class Explicit : IReader
            {
                /// <inheritdoc />
                string? IReader.Read(string key) => null;
                int IReader.Count => 0;
                event EventHandler IReader.Done { add { } remove { } }
            }

            public class Loop
            {
                /// <inheritdoc cref="B" />
                public void A() { }

                /// <inheritdoc cref="A" />
                public void B() { }

                /// <inheritdoc />
                public void Nothing() { }
            }
        }
        """;

    [Fact]
    public void Method_InheritsFromTheImplementedInterfaceMember()
    {
        using var assembly = TestAssembly.Compile(Source);

        var read = assembly.Describe().Type("ReaderBase").Member("Read");

        Assert.Equal("Reads a value by the key.", read.Summary);
        Assert.Equal("The key of the value.", Assert.Single(read.Parameters).Text);
        Assert.Equal("The value or null.", read.Returns);
        Assert.Equal("ArgumentException", Assert.Single(read.Exceptions).Type);
        Assert.Equal("M:Lib.IReader.Read(System.String)", read.InheritedDocFrom);
    }

    [Fact]
    public void PropertyAndEvent_InheritFromTheImplementedInterfaceMembers()
    {
        using var assembly = TestAssembly.Compile(Source);
        var readerBase = assembly.Describe().Type("ReaderBase");

        Assert.Equal("The number of values.", readerBase.Member("Count").Summary);
        Assert.Equal("P:Lib.IReader.Count", readerBase.Member("Count").InheritedDocFrom);
        Assert.Equal("Raised after a read.", readerBase.Member("Done").Summary);
    }

    [Fact]
    public void Override_InheritsThroughTheWholeChain_AndOwnTagsWin()
    {
        using var assembly = TestAssembly.Compile(Source);

        var read = assembly.Describe().Type("FileReader").Member("Read");

        // FileReader.Read -> ReaderBase.Read -> IReader.Read
        Assert.Equal("Reads a value by the key.", read.Summary);
        Assert.Equal("The key of the value.", Assert.Single(read.Parameters).Text);
        Assert.Equal("The file content.", read.Returns);
        Assert.Equal("M:Lib.ReaderBase.Read(System.String)", read.InheritedDocFrom);
    }

    [Fact]
    public void Override_InheritsFromTheBaseMember()
    {
        using var assembly = TestAssembly.Compile(Source);

        var close = assembly.Describe().Type("FileReader").Member("Close");

        Assert.Equal("Closes the reader.", close.Summary);
        Assert.Equal("Whether the pending reads are dropped.", Assert.Single(close.Parameters).Text);
    }

    [Fact]
    public void Cref_InheritsFromTheReferencedMember()
    {
        using var assembly = TestAssembly.Compile(Source);
        var fileReader = assembly.Describe().Type("FileReader");

        Assert.Equal("Closes the reader.", fileReader.Member("Shutdown").Summary);
        Assert.Equal("Whether the pending reads are dropped.", Assert.Single(fileReader.Member("Shutdown").Parameters).Text);
        Assert.Equal("The number of values.", fileReader.Member("Size").Summary);
        Assert.Equal("P:Lib.IReader.Count", fileReader.Member("Size").InheritedDocFrom);
    }

    [Fact]
    public void Type_InheritsFromTheBaseTypeOrInterface()
    {
        using var assembly = TestAssembly.Compile(Source);
        var description = assembly.Describe();

        var readerBase = description.Type("ReaderBase");
        var fileReader = description.Type("FileReader");

        Assert.Equal("Reads values.", readerBase.Summary);
        Assert.Equal("The interface remarks.", readerBase.Remarks);
        Assert.Equal("T:Lib.IReader", readerBase.InheritedDocFrom);
        Assert.Equal("Reads files.", fileReader.Summary);
        Assert.Equal("The interface remarks.", fileReader.Remarks);
    }

    [Fact]
    public void Constructor_InheritsFromTheBaseConstructorWithTheSameParameters()
    {
        using var assembly = TestAssembly.Compile(Source);

        var constructor = Assert.Single(assembly.Describe().Type("FileReader").Constructors);

        Assert.Equal("Creates the reader.", constructor.Summary);
        Assert.Equal("The reader name.", Assert.Single(constructor.Parameters).Text);
    }

    [Fact]
    public void ExplicitImplementation_InheritsFromTheInterfaceMember()
    {
        using var assembly = TestAssembly.Compile(Source);

        var read = Assert.Single(assembly.Describe(Akov.NetDocsProcessor.Input.AccessLevel.Private).Type("Explicit").Methods);

        Assert.Equal("Reads a value by the key.", read.Summary);
    }

    [Fact]
    public void CyclesAndMissingSources_DoNotBreakAnything()
    {
        using var assembly = TestAssembly.Compile(Source);

        var loop = assembly.Describe().Type("Loop");

        Assert.All(loop.Methods, m => Assert.Null(m.Summary));
        Assert.All(loop.Methods, m => Assert.Null(m.InheritedDocFrom));
    }
}
