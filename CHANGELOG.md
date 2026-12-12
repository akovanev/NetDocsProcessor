# Change log

The history of the versions 1.x is in the [wiki](https://github.com/akovanev/NetDocsProcessor/wiki).

## 2.0.0

The library was rewritten on top of the assembly metadata. It no longer loads the assembly, it returns much more of the API, and it has outputs made for language models.

### Added

* **`DocsProcessorApi.Describe`** returns an `AssemblyDescription`: the name, version and target framework of the assembly with its namespaces.
* **Declarations.** `TypeDescription.Signature` and `MemberDescription.Signature` are the full C# declarations.
* **Metadata of every member**, documented or not:
  * parameters with types, modifiers and default values;
  * generic type parameters with constraints;
  * the type of fields, properties and events.
* **Type relations.** `BaseType`, `Interfaces`, `Attributes`, `IsObsolete` and `ObsoleteMessage`.
* **More members.** Operators and conversions (`TypeDescription.Operators`), the values of enum members, the parameters and return type of delegates.
* **More tags.**
  * `<inheritdoc>`, with and without `cref`, from interfaces, base types and overridden members. `InheritedDocFrom` tells where the text came from.
  * `<seealso>` and `<value>`.
  * The `<param>` tags of a positional record become the summaries of its properties.
* **Text formats.** `GenerationSettings.TextFormat`: `Markdown` (default), `PlainText` or `Xml`.
* **Renderers** in `Akov.NetDocsProcessor.Rendering`: `ToOutline()`, `ToMarkdown()` and `ToJson()` for an assembly and for a type.
* **API diff.** `ApiDiff.Compare` lists the changes between two versions and marks the breaking ones. A change of the nullable annotations only is reported as compatible. A member that was moved to a base type is reported as removed.
* **Documentation gaps.** `DocumentationCoverage.Analyze` lists the types and members with missing documentation. Members that inherit the documentation from another assembly are counted separately.
* **Optional XML file.** `new AssemblyPaths(dllPath)` takes the XML file from the folder of the dll when it exists.
* **Dependencies.** `GenerationSettings.ReferencePaths` adds assemblies to resolve the dependencies with. `UseFrameworkReferences` turns the framework assemblies off.
* **The `netdocs` tool** (package `Akov.NetDocsProcessor.Tool`): a command line tool and an MCP server with the commands `outline`, `type`, `search`, `markdown`, `json`, `diff` and `gaps`.

### Changed

* **Target frameworks.** The library targets `netstandard2.1`, `net6.0`, `net8.0`, `net9.0`, `net10.0` and `net11.0`. The target `net7.0` was removed. On `netstandard2.1` and `net6.0` the package `System.Text.Json` 8.0.5 is referenced.
* **Loading.** The assembly is read as metadata only. It is not loaded into the process, its code is never executed and its dependencies do not have to be present.
* **Texts.** `Summary`, `Remarks`, `Example`, `Returns` and the parameter texts are Markdown by default. Set `TextFormat = DocTextFormat.Xml` to get the raw inner XML as before.
* **Urls.** `PageInfo.Url` always uses forward slashes. Before, the separator depended on the operating system. Overloads that got the same url now get a numeric suffix.
* **Names.**
  * `MemberDescription.Name` is the C# name. Before, it was the url segment such as `ctor-string-string`; that value is the last segment of `Self.Url` now.
  * `TypeDescription.FullName` is written as in C#: `Namespace.Outer<T>.Inner`.
  * `Self.DisplayName` of a type contains the generic arguments and the containing types.
* **`MemberDescription.MemberType`** is the enum `MemberType`. Before, it was a string.
* **Lists.** `Parameters`, `TypeParameters`, `Exceptions` and `SeeAlso` are never null. `SeeAlso` is a list of `ReferenceInfo`.
* **`PageInfo.ElementType`** is nullable and is null for members.
* **Order.** Namespaces and types are ordered by name.
* **Visibility.**
  * A nested type is returned only when all its containing types are visible.
  * `AccessLevel.Protected` and `AccessLevel.Internal` include the `protected internal` members.
  * A property accessor that is not visible for the access level is not written to the signature, and `HasGetMethod` and `HasSetMethod` tell the same.
* **Compiler-generated members** are not returned: the `value__` field of enums, the members the compiler adds to records, backing fields and closures.
* **Dependencies.** Roslyn was updated to 5.0.0.

### Removed

* `IDocsProcessor` and the constructor parameter of `DocsProcessorApi`. Override `DocsProcessorApi.Describe` instead.
* The public classes of the namespace `Akov.NetDocsProcessor.Xml`.
* `IXmlMemberBaseElement` and `IXmlMemberElement`. The common base class is `DocumentedElement`.
* `Texts.XmlCommentNotFound`. The `CommentId` is always set.
* `TypeDescription.Title` and `MemberDescription.Title`. Use `Name` or `Self.DisplayName`.
* `EnumMemberDescription.TypeParameters`.
* The dependency on `System.Configuration.ConfigurationManager`.

### Fixed

* The demo failed on Linux and macOS because it expected backslashes in the urls.
* Nullable annotations inside generic arguments were wrong for value types, for example `List<CountryType?>?` instead of `List<CountryType>?`.
* Members documented with `<inheritdoc>` had no texts.
* Fields had no type.
* The tests could not be run with `dotnet test` because the test runner package was missing.
