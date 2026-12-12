using Akov.NetDocsProcessor.Api;
using Akov.NetDocsProcessor.Common;
using Akov.NetDocsProcessor.Input;
using Akov.NetDocsProcessor.Tests.Helpers;

namespace Akov.NetDocsProcessor.Tests.Metadata;

public class MetadataTests
{
    private const string Shapes = """
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;

        [assembly: System.Reflection.AssemblyVersion("3.2.1.0")]

        namespace Shapes
        {
            public interface IShape { double Area { get; } }

            public abstract class Shape : IShape, IDisposable
            {
                public const int MaxSides = 12;
                public static readonly string Unit = "cm";
                protected Shape(string name) { Name = name; }
                public string Name { get; private set; }
                public string? Label { get; init; }
                public required int Sides { get; set; }
                public abstract double Area { get; }
                public virtual string Describe(string prefix = "shape", int count = 1, bool? flag = null) => prefix;
                public bool TryScale(ref double factor, out Shape? scaled, in int steps, params string[] tags) { scaled = null; return false; }
                public T Convert<T>(Func<Shape, T> converter) where T : class, IShape, new() => converter(this);
                public async Task<List<Dictionary<string, int?>>> LoadAsync() { await Task.Yield(); return new(); }
                public string this[int index] => Name;
                public event EventHandler<EventArgs>? Changed;
                public static Shape operator +(Shape left, Shape right) => left;
                public static implicit operator string(Shape shape) => shape.Name;
                public void Dispose() { Changed?.Invoke(this, EventArgs.Empty); }
                internal void Hidden() { }
                private int _secret;
                protected internal void Both() { _secret++; }
                private protected void Narrow() { }

                public class Corner { public int X; }
                internal class Cache { public int Size; public class Entry { } }
            }

            public sealed class Square : Shape
            {
                public Square() : base("square") { }
                public override double Area => 1;
                public override string Describe(string prefix = "square", int count = 1, bool? flag = null) => prefix;
            }

            public static class ShapeExtensions
            {
                public static bool IsBig(this IShape shape, double threshold = 10.5) => shape.Area > threshold;
            }

            public readonly struct Point { public Point(int x) { X = x; } public int X { get; } }
            public record Size(int Width, int Height);
            public enum Color : byte { Red = 1, Green = 2 }
            [Flags] public enum Sides { None = 0, Left = 1, Right = 2 }
            public delegate TResult Mapper<in TSource, out TResult>(TSource source) where TSource : notnull;
            internal class Internal { public void Run() { } }
        }

        public class InGlobalNamespace { }
        """;

    [Fact]
    public void Describe_ReadsAssemblyIdentity()
    {
        using var assembly = TestAssembly.Compile(Shapes);

        var description = assembly.Describe();

        Assert.Equal("TestLibrary", description.Name);
        Assert.Equal("3.2.1.0", description.Version);
        Assert.True(description.HasXmlDocumentation);
        Assert.Equal(new[] { "", "Shapes" }, description.Namespaces.Select(n => n.Name));
        Assert.Equal("(global)", description.Namespaces[0].Self.DisplayName);
    }

    [Fact]
    public void Describe_WritesTypeSignaturesAsCSharp()
    {
        using var assembly = TestAssembly.Compile(Shapes);

        var signatures = assembly.Describe().Types.Select(t => t.Signature).ToList();

        Assert.Contains("public interface IShape", signatures);
        Assert.Contains("public abstract class Shape : IShape, IDisposable", signatures);
        Assert.Contains("public sealed class Square : Shape", signatures);
        Assert.Contains("public static class ShapeExtensions", signatures);
        Assert.Contains("public readonly struct Point", signatures);
        Assert.Contains("public record Size", signatures);
        Assert.Contains("public enum Color : byte", signatures);
        Assert.Contains("public enum Sides", signatures);
        Assert.Contains("public delegate TResult Mapper<in TSource, out TResult>(TSource source) where TSource : notnull", signatures);
        Assert.Contains("public class Shape.Corner", signatures);
        Assert.Contains("public class InGlobalNamespace", signatures);
    }

    [Fact]
    public void Describe_WritesMemberSignaturesAsCSharp()
    {
        using var assembly = TestAssembly.Compile(Shapes);

        var shape = assembly.Describe(AccessLevel.Protected).Type("Shapes.Shape");
        var signatures = shape.Members.Select(m => m.Signature).ToList();

        Assert.Contains("public const int MaxSides = 12", signatures);
        Assert.Contains("public static readonly string Unit", signatures);
        Assert.Contains("protected Shape(string name)", signatures);
        Assert.Contains("public string Name { get; }", signatures);
        Assert.Contains("public string? Label { get; init; }", signatures);
        Assert.Contains("public required int Sides { get; set; }", signatures);
        Assert.Contains("public abstract double Area { get; }", signatures);
        Assert.Contains("public virtual string Describe(string prefix = \"shape\", int count = 1, bool? flag = null)", signatures);
        Assert.Contains("public bool TryScale(ref double factor, out Shape? scaled, in int steps, params string[] tags)", signatures);
        Assert.Contains("public T Convert<T>(Func<Shape, T> converter) where T : class, IShape, new()", signatures);
        Assert.Contains("public Task<List<Dictionary<string, int?>>> LoadAsync()", signatures);
        Assert.Contains("public string this[int index] { get; }", signatures);
        Assert.Contains("public event EventHandler<EventArgs>? Changed", signatures);
        Assert.Contains("public static Shape operator +(Shape left, Shape right)", signatures);
        Assert.Contains("public static implicit operator string(Shape shape)", signatures);
        Assert.Contains("protected internal void Both()", signatures);
    }

    [Fact]
    public void Describe_HidesAccessorsThatAreNotVisible()
    {
        using var assembly = TestAssembly.Compile(Shapes);

        var publicName = assembly.Describe().Type("Shapes.Shape").Member("Name");
        var privateName = assembly.Describe(AccessLevel.Private).Type("Shapes.Shape").Member("Name");

        Assert.Equal("public string Name { get; }", publicName.Signature);
        Assert.False(publicName.PayloadInfo.HasSetMethod);
        Assert.Equal("public string Name { get; private set; }", privateName.Signature);
        Assert.True(privateName.PayloadInfo.HasSetMethod);
    }

    [Fact]
    public void Describe_ReturnsTypedParameters_WithoutAnyXmlComments()
    {
        using var assembly = TestAssembly.Compile(Shapes);

        var method = assembly.Describe().Type("Shape").Member("TryScale");

        Assert.Equal(new[] { "factor", "scaled", "steps", "tags" }, method.Parameters.Select(p => p.Name));
        Assert.Equal(new[] { "double", "Shape?", "int", "string[]" }, method.Parameters.Select(p => p.Type));
        Assert.Equal(new[] { "ref", "out", "in", "params" }, method.Parameters.Select(p => p.Modifier));
        Assert.All(method.Parameters, p => Assert.Null(p.Text));
        Assert.Equal("bool", method.ReturnType);
    }

    [Fact]
    public void Describe_ReturnsDefaultValuesAndExtensionModifier()
    {
        using var assembly = TestAssembly.Compile(Shapes);
        var description = assembly.Describe();

        var describe = description.Type("Shape").Member("Describe");
        var isBig = description.Type("ShapeExtensions").Member("IsBig");

        Assert.Equal(new[] { "\"shape\"", "1", "null" }, describe.Parameters.Select(p => p.DefaultValue));
        Assert.All(describe.Parameters, p => Assert.True(p.IsOptional));
        Assert.Equal("this", isBig.Parameters[0].Modifier);
        Assert.Equal("10.5", isBig.Parameters[1].DefaultValue);
        Assert.True(isBig.PayloadInfo.IsExtensionMethod);
        Assert.Equal("public static bool IsBig(this IShape shape, double threshold = 10.5)", isBig.Signature);
    }

    [Fact]
    public void Describe_ReturnsGenericConstraints()
    {
        using var assembly = TestAssembly.Compile(Shapes);
        var description = assembly.Describe();

        var convert = description.Type("Shape").Member("Convert");
        var mapper = description.Type("Mapper");

        var typeParameter = Assert.Single(convert.TypeParameters);
        Assert.Equal("T", typeParameter.Name);
        Assert.Equal("class, IShape, new()", typeParameter.Constraints);
        Assert.Equal(new[] { "notnull", null }, mapper.TypeParameters.Select(p => p.Constraints));
        Assert.Equal("TResult", mapper.ReturnType);
        Assert.Equal("TSource", Assert.Single(mapper.Parameters).Type);
    }

    [Fact]
    public void Describe_ReturnsBaseTypeAndInterfaces()
    {
        using var assembly = TestAssembly.Compile(Shapes);
        var description = assembly.Describe();

        var shape = description.Type("Shapes.Shape");
        var square = description.Type("Square");
        var size = description.Type("Size");

        Assert.Null(shape.BaseType);
        Assert.Equal(new[] { "IShape", "IDisposable" }, shape.Interfaces);
        Assert.Equal("Shape", square.BaseType);
        Assert.Equal(ElementType.Record, size.ElementType);
        Assert.Empty(size.Interfaces);
        Assert.Null(description.Type("Point").BaseType);
        Assert.Equal(ElementType.Struct, description.Type("Point").ElementType);
    }

    [Fact]
    public void Describe_ReturnsModifiers()
    {
        using var assembly = TestAssembly.Compile(Shapes);
        var description = assembly.Describe();
        var shape = description.Type("Shapes.Shape");

        Assert.True(shape.PayloadInfo.IsAbstract);
        Assert.True(description.Type("ShapeExtensions").PayloadInfo.IsStatic);
        Assert.True(description.Type("Point").PayloadInfo.IsReadOnlyType);
        Assert.True(shape.Member("MaxSides").PayloadInfo.IsConst);
        Assert.True(shape.Member("Unit").PayloadInfo.IsReadOnlyField);
        Assert.True(shape.Member("Describe").PayloadInfo.IsVirtual);
        Assert.True(shape.Member("LoadAsync").PayloadInfo.IsAsync);
        Assert.True(shape.Member("Convert").PayloadInfo.IsGenericMethod);
        Assert.True(shape.Member("this").PayloadInfo.IsIndexer);
        Assert.True(shape.Member("Label").PayloadInfo.IsInitOnly);
        Assert.True(shape.Member("Sides").PayloadInfo.IsRequired);
        Assert.True(description.Type("Square").Member("Area").PayloadInfo.IsOverride);
    }

    [Fact]
    public void Describe_ReturnsEnumMembersWithValues()
    {
        using var assembly = TestAssembly.Compile(Shapes);
        var description = assembly.Describe();

        Assert.Equal(new[] { "Red = 1", "Green = 2" }, description.Type("Color").EnumMembers.Select(m => m.ToString()));
        Assert.Equal(new[] { "None", "Left", "Right" }, description.Type("Sides").EnumMembers.Select(m => m.Name));
        Assert.Contains(description.Type("Sides").Attributes, a => a.Text == "[Flags]");
    }

    [Fact]
    public void Describe_SplitsMembersByKind()
    {
        using var assembly = TestAssembly.Compile(Shapes);
        var shape = assembly.Describe().Type("Shapes.Shape");

        Assert.Equal(new[] { "MaxSides", "Unit" }, shape.Fields.Select(m => m.Name));
        Assert.Empty(shape.Constructors);
        Assert.Equal(new[] { "Name", "Label", "Sides", "Area", "this" }, shape.Properties.Select(m => m.Name));
        Assert.Equal(new[] { "Describe", "TryScale", "Convert", "LoadAsync", "Dispose" }, shape.Methods.Select(m => m.Name));
        Assert.Equal(2, shape.Operators.Count);
        Assert.Equal(new[] { "Changed" }, shape.Events.Select(m => m.Name));
        Assert.All(shape.Operators, m => Assert.Equal(MemberType.Operator, m.MemberType));
    }

    [Theory]
    [InlineData(AccessLevel.Public, new string[0])]
    [InlineData(AccessLevel.Protected, new[] { "Both" })]
    [InlineData(AccessLevel.Internal, new[] { "Hidden", "Both" })]
    [InlineData(AccessLevel.ProtectedInternal, new[] { "Hidden", "Both", "Narrow" })]
    [InlineData(AccessLevel.Private, new[] { "Hidden", "Both", "Narrow" })]
    public void Describe_FiltersMembersByAccessLevel(AccessLevel accessLevel, string[] expected)
    {
        using var assembly = TestAssembly.Compile(Shapes);

        var methods = assembly.Describe(accessLevel).Type("Shapes.Shape").Methods.Select(m => m.Name).ToList();

        Assert.Equal(expected, methods.Where(m => m is "Hidden" or "Both" or "Narrow"));
    }

    [Fact]
    public void Describe_FiltersTypesByAccessLevel_IncludingTheContainingTypes()
    {
        using var assembly = TestAssembly.Compile(Shapes);

        var publicTypes = assembly.Describe().Types.Select(t => t.Self.DisplayName).ToList();
        var internalTypes = assembly.Describe(AccessLevel.Internal).Types.Select(t => t.Self.DisplayName).ToList();

        Assert.Contains("Shape.Corner", publicTypes);
        Assert.DoesNotContain("Internal", publicTypes);
        Assert.DoesNotContain("Shape.Cache", publicTypes);
        // A public type nested into an internal one is not reachable from the outside.
        Assert.DoesNotContain("Shape.Cache.Entry", publicTypes);
        Assert.Contains("Internal", internalTypes);
        Assert.Contains("Shape.Cache.Entry", internalTypes);
    }

    [Fact]
    public void Describe_SkipsCompilerGeneratedMembers()
    {
        using var assembly = TestAssembly.Compile(Shapes);
        var description = assembly.Describe(AccessLevel.Private);

        var size = description.Type("Size");

        Assert.Equal(new[] { "Width", "Height" }, size.Properties.Select(p => p.Name));
        Assert.Equal("public Size(int Width, int Height)", Assert.Single(size.Constructors).Signature);
        Assert.Empty(size.Methods);
        Assert.Empty(size.Operators);
        Assert.Empty(size.Fields);
        Assert.Equal(new[] { "_secret" }, description.Type("Shapes.Shape").Fields.Select(f => f.Name).Except(new[] { "MaxSides", "Unit" }));
        Assert.DoesNotContain(description.Types, t => t.Name.Contains('<'));
        Assert.DoesNotContain(description.Types.SelectMany(t => t.Members), m => m.Name.Contains('<'));
    }

    [Fact]
    public void Describe_DoesNotInventStructConstructors()
    {
        using var assembly = TestAssembly.Compile(Shapes);

        var point = assembly.Describe().Type("Point");

        Assert.Equal("public Point(int x)", Assert.Single(point.Constructors).Signature);
    }

    [Fact]
    public void Describe_BuildsUrlsWithForwardSlashes_UniqueForEveryMember()
    {
        using var assembly = TestAssembly.Compile("""
            using System.Collections.Generic;
            namespace TestLibrary.Data
            {
                public class Store<T>
                {
                    public void Save(List<int> items) { }
                    public void Save(List<string> items) { }
                    public void Save<TItem>(TItem[] items, T owner) { }
                    public class Entry { public int Id { get; set; } }
                }
            }
            """);

        var description = assembly.Describe();
        var store = description.Type("Store");
        var urls = description.Types.SelectMany(t => t.Members).Select(m => m.Self.Url).ToList();

        Assert.Equal("Data", description.Namespaces.Single().Self.Url);
        Assert.Equal("Data/Store`1", store.Self.Url);
        Assert.Equal("Data/Store`1.Entry", description.Type("Store<T>.Entry").Self.Url);
        Assert.Equal(
            new[]
            {
                "Data/Store`1/methods/save-list-1",
                "Data/Store`1/methods/save-list-1-2",
                "Data/Store`1/methods/save-1-titem-array-t"
            },
            store.Methods.Select(m => m.Self.Url));
        Assert.Contains("Data/Store`1.Entry/properties/Id", urls);
        Assert.Equal(urls.Count, urls.Distinct().Count());
        Assert.DoesNotContain(urls, u => u.Contains('\\'));
    }

    [Fact]
    public void Describe_ReturnsAttributesAndObsoleteState()
    {
        using var assembly = TestAssembly.Compile("""
            using System;
            using System.ComponentModel;
            namespace Lib
            {
                [Obsolete("Use NewApi instead.")]
                [Serializable]
                public class OldApi
                {
                    [Obsolete]
                    public void Run() { }
                    [DisplayName("The size"), EditorBrowsable(EditorBrowsableState.Never)]
                    public int Size { get; set; }
                    public async System.Threading.Tasks.Task Wait() { await System.Threading.Tasks.Task.Yield(); }
                }
            }
            """);

        var type = assembly.Describe().Type("OldApi");

        Assert.True(type.IsObsolete);
        Assert.Equal("Use NewApi instead.", type.ObsoleteMessage);
        Assert.Contains(type.Attributes, a => a.Text == "[Obsolete(\"Use NewApi instead.\")]");
        Assert.True(type.Member("Run").IsObsolete);
        Assert.Null(type.Member("Run").ObsoleteMessage);
        Assert.Equal(
            new[] { "[DisplayName(\"The size\")]", "[EditorBrowsable(System.ComponentModel.EditorBrowsableState.Never)]" },
            type.Member("Size").Attributes.Select(a => a.Text));
        // The attributes of the compiler are not a part of the API.
        Assert.Empty(type.Member("Wait").Attributes);
    }

    [Fact]
    public void Describe_ReadsMetadataOnly_TheAssemblyIsNotLoadedAndDependenciesCanBeMissing()
    {
        using var dependency = TestAssembly.Compile(
            "namespace Dep { public class Base { } public interface IMarker { } }", "MissingDependency");
        using var assembly = TestAssembly.Compile("""
            namespace Lib
            {
                public class Derived : Dep.Base, Dep.IMarker
                {
                    public Dep.Base? Parent { get; set; }
                    public System.Collections.Generic.List<Dep.Base> Find(Dep.IMarker marker, int count) => new();
                }
            }
            """, "NeverLoadedLibrary", dependency);

        // The dependency is in another folder and is deleted, so it cannot be resolved in any way.
        dependency.Dispose();
        Assert.False(File.Exists(dependency.DllPath));

        var derived = assembly.Describe().Type("Derived");

        Assert.Equal("Base", derived.BaseType);
        Assert.Equal(new[] { "IMarker" }, derived.Interfaces);
        Assert.Equal("public List<Base> Find(IMarker marker, int count)", derived.Member("Find").Signature);
        Assert.DoesNotContain(
            AppDomain.CurrentDomain.GetAssemblies(),
            a => a.GetName().Name is "NeverLoadedLibrary" or "MissingDependency");
    }

    [Fact]
    public void Describe_UsesAssembliesFromReferencePaths()
    {
        using var dependency = TestAssembly.Compile(
            "namespace Dep { public enum Mode { Fast = 1, Slow = 2 } }", "Dependency");
        using var assembly = TestAssembly.Compile(
            "namespace Lib { public class Runner { public void Run(Dep.Mode mode = Dep.Mode.Slow) { } } }",
            "Runner", dependency);

        var settings = new GenerationSettings();
        settings.ReferencePaths.Add(dependency.Folder);

        var withReference = new DocsProcessorApi().Describe(assembly.Paths, settings).Type("Runner").Member("Run");
        var withoutReference = assembly.Describe().Type("Runner").Member("Run");

        // The enum member name can be shown only when the enum is resolved.
        Assert.Equal("public void Run(Mode mode = Slow)", withReference.Signature);
        Assert.Equal("Mode.Slow", Assert.Single(withReference.Parameters).DefaultValue);
        Assert.Equal("public void Run(Mode mode = 2)", withoutReference.Signature);
        Assert.Equal("2", Assert.Single(withoutReference.Parameters).DefaultValue);
        Assert.Equal("Mode", Assert.Single(withoutReference.Parameters).Type);
    }

    [Fact]
    public void Describe_WithoutFrameworkReferences_StillReturnsTheApi()
    {
        using var assembly = TestAssembly.Compile(Shapes);

        var description = new DocsProcessorApi().Describe(
            assembly.Paths, new GenerationSettings { UseFrameworkReferences = false });

        var shape = description.Type("Shapes.Shape");
        Assert.Null(shape.BaseType);
        Assert.Equal(5, shape.Methods.Count);
        Assert.Equal("Describe", shape.Member("Describe").Name);

        // The kinds of the types do not depend on the framework being resolved.
        Assert.Equal(ElementType.Enum, description.Type("Color").ElementType);
        Assert.Equal(new[] { "Red = 1", "Green = 2" }, description.Type("Color").EnumMembers.Select(m => m.ToString()));
        Assert.Equal(ElementType.Struct, description.Type("Point").ElementType);
        Assert.Null(description.Type("Point").BaseType);
        Assert.Equal(ElementType.Delegate, description.Type("Mapper").ElementType);
        Assert.Equal("TSource", Assert.Single(description.Type("Mapper").Parameters).Type);
        Assert.Equal(ElementType.Record, description.Type("Size").ElementType);
        Assert.Equal(ElementType.Interface, description.Type("IShape").ElementType);
        Assert.Equal(ElementType.Class, description.Type("ShapeExtensions").ElementType);

        var signatures = description.Types.Select(t => t.Signature).ToList();
        Assert.Contains("public enum Color", signatures);
        // The readonly modifier is an attribute of the framework, so it is not recognized in this mode.
        Assert.Contains("public struct Point", signatures);
        Assert.Contains("public delegate TResult Mapper<in TSource, out TResult>(TSource source) where TSource : notnull", signatures);
        Assert.Contains("public static class ShapeExtensions", signatures);
        Assert.Empty(description.Type("Mapper").Members);
        Assert.Empty(description.Type("Color").Members);
    }

    [Fact]
    public void Describe_WithoutXmlFile_ReturnsTheApiWithoutTexts()
    {
        using var assembly = TestAssembly.Compile("namespace Lib { /// <summary>Text.</summary>\npublic class Documented { } }");
        File.Delete(assembly.XmlPath);

        var description = new DocsProcessorApi().Describe(new AssemblyPaths(assembly.DllPath));

        Assert.False(description.HasXmlDocumentation);
        Assert.Null(description.Type("Documented").Summary);
    }

    [Fact]
    public void Describe_FindsXmlFileNextToTheDll()
    {
        using var assembly = TestAssembly.Compile("namespace Lib { /// <summary>Text.</summary>\npublic class Documented { } }");

        var description = new DocsProcessorApi().Describe(new AssemblyPaths(assembly.DllPath));

        Assert.True(description.HasXmlDocumentation);
        Assert.Equal("Text.", description.Type("Documented").Summary);
    }

    [Fact]
    public void Describe_MissingFiles_Throws()
    {
        using var assembly = TestAssembly.Compile("public class A { }");
        string missing = Path.Combine(assembly.Folder, "Missing");

        Assert.Throws<FileNotFoundException>(() => new DocsProcessorApi().Describe(new AssemblyPaths(missing + ".dll")));
        Assert.Throws<FileNotFoundException>(
            () => new DocsProcessorApi().Describe(new AssemblyPaths(assembly.DllPath, missing + ".xml")));
    }

    [Fact]
    public void Describe_NotAnAssembly_Throws()
    {
        using var assembly = TestAssembly.Compile("public class A { }");
        string fake = Path.Combine(assembly.Folder, "Fake.dll");
        File.WriteAllText(fake, "this is not a portable executable");

        var exception = Assert.Throws<InvalidOperationException>(() => new DocsProcessorApi().Describe(new AssemblyPaths(fake)));
        Assert.Contains("is not a .NET assembly", exception.Message);
    }

    [Fact]
    public void Describe_BrokenXml_Throws()
    {
        using var assembly = TestAssembly.Compile("public class A { }");
        File.WriteAllText(assembly.XmlPath, "<doc><members>");

        Assert.Throws<InvalidOperationException>(() => assembly.Describe());
    }

    [Fact]
    public void ObtainDocumentation_ReturnsTheNamespaces()
    {
        using var assembly = TestAssembly.Compile(Shapes);

        var namespaces = new DocsProcessorApi()
            .ObtainDocumentation(assembly.Paths, new GenerationSettings { AccessLevel = AccessLevel.Protected })
            .ToList();

        Assert.Equal(new[] { "", "Shapes" }, namespaces.Select(n => n.Name));
        Assert.All(namespaces, n => Assert.Equal(ElementType.Namespace, n.ElementType));
    }

    [Theory]
    [InlineData("Shapes.Shape", "Shape")]
    [InlineData("T:Shapes.Shape", "Shape")]
    [InlineData("square", "Square")]
    [InlineData("mapper", "Mapper<TSource, TResult>")]
    [InlineData("Mapper<TSource, TResult>", "Mapper<TSource, TResult>")]
    [InlineData("Mapper`2", "Mapper<TSource, TResult>")]
    [InlineData("Shape.Corner", "Shape.Corner")]
    [InlineData("corner", "Shape.Corner")]
    public void FindTypes_MatchesDifferentNameForms(string name, string expected)
    {
        using var assembly = TestAssembly.Compile(Shapes);

        var type = Assert.Single(assembly.Describe().FindTypes(name));

        Assert.Equal(expected, type.Self.DisplayName);
    }

    [Fact]
    public void FindTypes_UnknownName_ReturnsNothing()
    {
        using var assembly = TestAssembly.Compile(Shapes);

        Assert.Empty(assembly.Describe().FindTypes("Triangle"));
        Assert.Empty(assembly.Describe().FindTypes(" "));
    }
}
