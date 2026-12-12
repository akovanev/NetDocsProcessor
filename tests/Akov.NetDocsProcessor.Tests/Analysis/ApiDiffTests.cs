using Akov.NetDocsProcessor.Analysis;
using Akov.NetDocsProcessor.Input;
using Akov.NetDocsProcessor.Tests.Helpers;

namespace Akov.NetDocsProcessor.Tests.Analysis;

public class ApiDiffTests
{
    private const string Version1 = """
        using System;
        [assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
        namespace Lib
        {
            public interface IStore { void Save(string key); }
            public abstract class StoreBase { public abstract void Open(); protected virtual void Close() { } }
            public class Client
            {
                public Client(string url) { }
                public string Get(string path) => path;
                public void Send(string body, int retries) { }
                public int Timeout { get; set; }
                public void Legacy() { }
                public void Unchanged(int value = 1) { }
            }
            public class Removed { public void Run() { } }
            public class Plain { }
            public class Open { }
            public enum Mode { Fast = 0, Slow = 1, Old = 2 }
            internal class Hidden { public void Run() { } }
        }
        """;

    private const string Version2 = """
        using System;
        [assembly: System.Reflection.AssemblyVersion("2.0.0.0")]
        namespace Lib
        {
            public interface IStore { void Save(string key); void Delete(string key); }
            public abstract class StoreBase { public abstract void Open(); protected virtual void Close() { } public abstract void Flush(); public void Reset() { } }
            public class Client
            {
                public Client(string url) { }
                public Uri Get(string path) => new Uri(path);
                public void Send(string body, TimeSpan timeout) { }
                public int Timeout { get; }
                [Obsolete("Use Get.")] public void Legacy() { }
                public void Unchanged(int value = 1) { }
                public void Added() { }
            }
            public class Plain : IDisposable { public void Dispose() { } }
            public sealed class Open { }
            public class Brand { }
            public enum Mode { Fast = 0, Slow = 5, New = 3 }
            internal class Hidden { }
        }
        """;

    private static ApiDiffResult Compare(string oldSource, string newSource)
    {
        using var oldAssembly = TestAssembly.Compile(oldSource);
        using var newAssembly = TestAssembly.Compile(newSource);
        return ApiDiff.Compare(oldAssembly.Describe(AccessLevel.Protected), newAssembly.Describe(AccessLevel.Protected));
    }

    private static ApiChange Change(ApiDiffResult result, string commentId, ApiChangeKind kind)
        => Assert.Single(result.Changes, c => c.CommentId == commentId && c.Kind == kind);

    [Fact]
    public void Compare_SameAssembly_HasNoChanges()
    {
        var result = Compare(Version1, Version1);

        Assert.Empty(result.Changes);
        Assert.False(result.HasBreakingChanges);
        Assert.Contains("No API changes.", result.ToMarkdown());
    }

    [Fact]
    public void ToMarkdown_WarnsWhenTheTargetFrameworksDiffer()
    {
        using var assembly = TestAssembly.Compile(Version1);
        var oldApi = assembly.Describe();
        var newApi = assembly.Describe();
        oldApi.TargetFramework = ".NETStandard,Version=v2.0";
        newApi.TargetFramework = ".NETCoreApp,Version=v6.0";

        var different = ApiDiff.Compare(oldApi, newApi);
        var same = ApiDiff.Compare(oldApi, oldApi);

        Assert.Equal(".NETStandard,Version=v2.0", different.OldTargetFramework);
        Assert.Equal(".NETCoreApp,Version=v6.0", different.NewTargetFramework);
        Assert.Contains(
            "> The versions were built for different target frameworks (.NETStandard,Version=v2.0 and .NETCoreApp,Version=v6.0)",
            different.ToMarkdown());
        Assert.DoesNotContain("different target frameworks", same.ToMarkdown());
    }

    [Fact]
    public void Compare_ReadsTheVersions()
    {
        var result = Compare(Version1, Version2);

        Assert.Equal("1.0.0.0", result.OldVersion);
        Assert.Equal("2.0.0.0", result.NewVersion);
        Assert.True(result.HasBreakingChanges);
    }

    [Fact]
    public void Compare_RemovedType_IsBreaking_AndItsMembersAreNotListed()
    {
        var result = Compare(Version1, Version2);

        var change = Change(result, "T:Lib.Removed", ApiChangeKind.Removed);
        Assert.True(change.IsBreaking);
        Assert.Equal("public class Removed", change.OldSignature);
        Assert.DoesNotContain(result.Changes, c => c.CommentId == "M:Lib.Removed.Run");
    }

    [Fact]
    public void Compare_AddedType_IsNotBreaking()
    {
        var result = Compare(Version1, Version2);

        Assert.False(Change(result, "T:Lib.Brand", ApiChangeKind.Added).IsBreaking);
        Assert.DoesNotContain(result.Changes, c => c.CommentId == "M:Lib.Brand.#ctor");
    }

    [Fact]
    public void Compare_ChangedReturnType_IsBreaking()
    {
        var result = Compare(Version1, Version2);

        var change = Change(result, "M:Lib.Client.Get(System.String)", ApiChangeKind.Changed);
        Assert.True(change.IsBreaking);
        Assert.Equal("public string Get(string path)", change.OldSignature);
        Assert.Equal("public Uri Get(string path)", change.NewSignature);
        Assert.Equal("Lib.Client", change.Type);
    }

    [Fact]
    public void Compare_ChangedParameterTypes_AreRemovedAndAdded()
    {
        var result = Compare(Version1, Version2);

        Assert.True(Change(result, "M:Lib.Client.Send(System.String,System.Int32)", ApiChangeKind.Removed).IsBreaking);
        Assert.False(Change(result, "M:Lib.Client.Send(System.String,System.TimeSpan)", ApiChangeKind.Added).IsBreaking);
    }

    [Fact]
    public void Compare_RemovedSetter_IsBreaking()
    {
        var result = Compare(Version1, Version2);

        var change = Change(result, "P:Lib.Client.Timeout", ApiChangeKind.Changed);
        Assert.True(change.IsBreaking);
        Assert.Equal("public int Timeout { get; }", change.NewSignature);
    }

    [Fact]
    public void Compare_NewObsoleteAttribute_IsDeprecation()
    {
        var result = Compare(Version1, Version2);

        var change = Change(result, "M:Lib.Client.Legacy", ApiChangeKind.Deprecated);
        Assert.False(change.IsBreaking);
        Assert.Equal("Marked as obsolete: Use Get.", change.Description);
    }

    [Fact]
    public void Compare_AddedMember_IsNotBreaking_UnlessItHasToBeImplemented()
    {
        var result = Compare(Version1, Version2);

        Assert.False(Change(result, "M:Lib.Client.Added", ApiChangeKind.Added).IsBreaking);
        Assert.False(Change(result, "M:Lib.StoreBase.Reset", ApiChangeKind.Added).IsBreaking);

        var interfaceMember = Change(result, "M:Lib.IStore.Delete(System.String)", ApiChangeKind.Added);
        Assert.True(interfaceMember.IsBreaking);
        Assert.Contains("existing implementations", interfaceMember.Description);

        var abstractMember = Change(result, "M:Lib.StoreBase.Flush", ApiChangeKind.Added);
        Assert.True(abstractMember.IsBreaking);
        Assert.Contains("derived types", abstractMember.Description);
    }

    [Fact]
    public void Compare_TypeDeclaration_NewInterfaceIsCompatible_SealingIsBreaking()
    {
        var result = Compare(Version1, Version2);

        var plain = Change(result, "T:Lib.Plain", ApiChangeKind.Changed);
        Assert.False(plain.IsBreaking);
        Assert.Equal("public class Plain : IDisposable", plain.NewSignature);

        Assert.True(Change(result, "T:Lib.Open", ApiChangeKind.Changed).IsBreaking);
    }

    [Fact]
    public void Compare_NullableAnnotationsOnly_IsNotBreaking_ButNullableValueTypesAre()
    {
        var result = Compare(
            """
            #nullable enable
            using System.Collections.Generic;
            namespace Lib
            {
                public class Api : IEnumerable<string>
                {
                    public string Find(string key, List<string> items) => key;
                    public string Name { get; set; } = "";
                    public int Count() => 0;
                    public IEnumerator<string> GetEnumerator() => null!;
                    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null!;
                }
            }
            """,
            """
            #nullable enable
            using System.Collections.Generic;
            namespace Lib
            {
                public class Api : IEnumerable<string?>
                {
                    public string? Find(string? key, List<string?> items) => key;
                    public string? Name { get; set; }
                    public int? Count() => 0;
                    public IEnumerator<string?> GetEnumerator() => null!;
                    System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator() => null!;
                }
            }
            """);

        var find = Change(result, "M:Lib.Api.Find(System.String,System.Collections.Generic.List{System.String})", ApiChangeKind.Changed);
        Assert.False(find.IsBreaking);
        Assert.Equal("public string? Find(string? key, List<string?> items)", find.NewSignature);
        Assert.StartsWith("Only the nullable annotations changed", find.Description);

        Assert.False(Change(result, "P:Lib.Api.Name", ApiChangeKind.Changed).IsBreaking);
        Assert.False(Change(result, "T:Lib.Api", ApiChangeKind.Changed).IsBreaking);

        // int and int? are different types at run time.
        var count = Assert.Single(result.BreakingChanges);
        Assert.Equal("M:Lib.Api.Count", count.CommentId);
    }

    [Fact]
    public void Compare_EnumMembers()
    {
        var result = Compare(Version1, Version2);

        Assert.True(Change(result, "F:Lib.Mode.Old", ApiChangeKind.Removed).IsBreaking);
        Assert.False(Change(result, "F:Lib.Mode.New", ApiChangeKind.Added).IsBreaking);

        var changed = Change(result, "F:Lib.Mode.Slow", ApiChangeKind.Changed);
        Assert.True(changed.IsBreaking);
        Assert.Equal("Slow = 1", changed.OldSignature);
        Assert.Equal("Slow = 5", changed.NewSignature);
    }

    [Fact]
    public void Compare_IgnoresWhatIsNotVisibleAndWhatDidNotChange()
    {
        var result = Compare(Version1, Version2);

        Assert.DoesNotContain(result.Changes, c => c.CommentId.Contains("Hidden"));
        Assert.DoesNotContain(result.Changes, c => c.CommentId.Contains("Unchanged"));
        Assert.DoesNotContain(result.Changes, c => c.CommentId == "M:Lib.Client.#ctor(System.String)");
        Assert.DoesNotContain(result.Changes, c => c.CommentId == "M:Lib.StoreBase.Close");
    }

    [Fact]
    public void Compare_BreakingChangesGoFirst()
    {
        var result = Compare(Version1, Version2);

        int breaking = result.BreakingChanges.Count();
        Assert.Equal(9, breaking);
        Assert.Equal(17, result.Changes.Count);
        Assert.All(result.Changes.Take(breaking), c => Assert.True(c.IsBreaking));
        Assert.All(result.Changes.Skip(breaking), c => Assert.False(c.IsBreaking));
    }

    [Fact]
    public void ToMarkdown_GroupsTheChanges()
    {
        string markdown = Compare(Version1, Version2).ToMarkdown();

        Assert.StartsWith("# API changes: TestLibrary 1.0.0.0 → TestLibrary 2.0.0.0\n\n9 breaking, 8 non-breaking.\n", markdown);
        Assert.Contains("\n## Breaking changes\n", markdown);
        Assert.Contains("\n### Lib.Client\n", markdown);
        Assert.Contains(
            "- Changed: `public string Get(string path)` → `public Uri Get(string path)`. The method declaration changed.\n",
            markdown);
        Assert.Contains("- Removed: `public class Removed`. The type was removed.\n", markdown);
        Assert.Contains("\n## Deprecated\n", markdown);
        Assert.Contains("\n## Added\n", markdown);
        Assert.Contains("\n## Other changes\n", markdown);
        Assert.True(markdown.IndexOf("## Breaking changes", StringComparison.Ordinal)
                    < markdown.IndexOf("## Added", StringComparison.Ordinal));
    }
}
