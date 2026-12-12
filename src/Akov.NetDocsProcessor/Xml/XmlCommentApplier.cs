using System.Xml.Linq;
using Akov.NetDocsProcessor.Common;
using Akov.NetDocsProcessor.Output;
using Microsoft.CodeAnalysis;

namespace Akov.NetDocsProcessor.Xml;

/// <summary>
/// Copies the xml comments to the output model, resolving the inheritdoc tags on the way.
/// </summary>
internal sealed class XmlCommentApplier
{
    private readonly Compilation _compilation;
    private readonly XmlDocFile _docs;
    private readonly DocTextRenderer _renderer;
    private readonly IReadOnlyDictionary<string, string> _names;
    private readonly IReadOnlyDictionary<string, string> _urls;

    /// <param name="compilation">The compilation the symbols belong to.</param>
    /// <param name="docs">The xml documentation file.</param>
    /// <param name="renderer">The text renderer.</param>
    /// <param name="names">The display names of the known elements by the comment id.</param>
    /// <param name="urls">The page urls of the known elements by the comment id.</param>
    public XmlCommentApplier(
        Compilation compilation,
        XmlDocFile docs,
        DocTextRenderer renderer,
        IReadOnlyDictionary<string, string> names,
        IReadOnlyDictionary<string, string> urls)
    {
        _compilation = compilation;
        _docs = docs;
        _renderer = renderer;
        _names = names;
        _urls = urls;
    }

    public void Apply(DocumentedElement element, ISymbol symbol)
    {
        var resolved = Resolve(symbol, new HashSet<string>(StringComparer.Ordinal));
        if (resolved is null) return;

        var (xml, inheritedFrom) = resolved.Value;

        element.HasInheritDoc = _docs.TryGet(element.CommentId, out var own) && own.Element("inheritdoc") is not null;
        element.InheritedDocFrom = inheritedFrom;
        element.Summary = _renderer.Render(xml.Element("summary"));
        element.Remarks = _renderer.Render(xml.Element("remarks"));
        element.Example = _renderer.Render(xml.Element("example"));
        element.SeeAlso = xml.Elements("seealso").Select(CreateReference).ToList();

        switch (element)
        {
            case TypeDescription type:
                ApplyTypeParameters(type.TypeParameters, xml);
                ApplyParameters(type.Parameters, xml);
                type.Returns = _renderer.Render(xml.Element("returns"));
                break;
            case MemberDescription member:
                ApplyTypeParameters(member.TypeParameters, xml);
                ApplyParameters(member.Parameters, xml);
                member.Returns = _renderer.Render(xml.Element("returns"));
                member.Value = _renderer.Render(xml.Element("value"));
                member.Exceptions = xml.Elements("exception").Select(CreateException).ToList();
                break;
        }
    }

    /// <summary>
    /// The positional parameters of a record are documented with the param tags of the record itself.
    /// The text is copied to the generated properties that have no summary of their own.
    /// </summary>
    public void ApplyRecordParameters(TypeDescription type)
    {
        if (type.ElementType != ElementType.Record && type.ElementType != ElementType.Struct) return;
        if (!_docs.TryGet(type.CommentId, out var xml)) return;

        foreach (var parameter in xml.Elements("param"))
        {
            string? name = (string?)parameter.Attribute("name");
            var property = type.Properties.FirstOrDefault(p => p.Name == name && p.Summary is null);
            if (property is not null) property.Summary = _renderer.Render(parameter);
        }
    }

    private void ApplyParameters(List<ParameterInfo> parameters, XElement xml)
    {
        foreach (var parameter in parameters)
        {
            var tag = xml.Elements("param").FirstOrDefault(p => (string?)p.Attribute("name") == parameter.Name);
            parameter.Text = _renderer.Render(tag);
        }
    }

    private void ApplyTypeParameters(List<TypeParameterInfo> typeParameters, XElement xml)
    {
        foreach (var typeParameter in typeParameters)
        {
            var tag = xml.Elements("typeparam").FirstOrDefault(p => (string?)p.Attribute("name") == typeParameter.Name);
            typeParameter.Text = _renderer.Render(tag);
        }
    }

    private ExceptionInfo CreateException(XElement exception)
    {
        string? cref = (string?)exception.Attribute("cref");
        return new ExceptionInfo
        {
            Reference = cref,
            Type = cref is null ? null : GetReferenceName(cref),
            Text = _renderer.Render(exception)
        };
    }

    private ReferenceInfo CreateReference(XElement seeAlso)
    {
        string? cref = (string?)seeAlso.Attribute("cref");
        string? href = (string?)seeAlso.Attribute("href");
        string? text = _renderer.Render(seeAlso);

        return new ReferenceInfo
        {
            DisplayName = text ?? (cref is not null ? GetReferenceName(cref) : href ?? string.Empty),
            CommentId = cref,
            Url = href ?? (cref is not null && _urls.TryGetValue(cref, out string? url) ? url : null)
        };
    }

    public string GetReferenceName(string cref)
        => _names.TryGetValue(cref, out string? name) ? name : DocTextRenderer.GetShortReferenceName(cref);

    private (XElement Xml, string? InheritedFrom)? Resolve(ISymbol symbol, HashSet<string> visiting)
    {
        string? id = symbol.OriginalDefinition.GetDocumentationCommentId();
        if (id is null || !visiting.Add(id)) return null;

        try
        {
            if (!_docs.TryGet(id, out var own)) return null;

            var inherit = own.Element("inheritdoc");
            if (inherit is null) return (own, null);

            XElement? source = null;
            string? sourceId = null;

            if ((string?)inherit.Attribute("cref") is { } cref)
            {
                var target = DocumentationCommentId.GetFirstSymbolForDeclarationId(cref, _compilation);
                source = target is not null ? Resolve(target, visiting)?.Xml : null;
                if (source is null && !visiting.Contains(cref) && _docs.TryGet(cref, out var direct)) source = direct;
                if (source is not null) sourceId = cref;
            }
            else
            {
                foreach (var candidate in GetInheritanceCandidates(symbol))
                {
                    source = Resolve(candidate, visiting)?.Xml;
                    if (source is null) continue;

                    sourceId = candidate.OriginalDefinition.GetDocumentationCommentId();
                    break;
                }
            }

            var merged = new XElement(own);
            merged.Elements("inheritdoc").Remove();

            bool inherited = false;
            if (source is not null)
            {
                foreach (var child in source.Elements())
                {
                    if (merged.Elements(child.Name).Any(existing => IsSameTag(existing, child))) continue;

                    merged.Add(new XElement(child));
                    inherited = true;
                }
            }

            return (merged, inherited ? sourceId : null);
        }
        finally
        {
            visiting.Remove(id);
        }
    }

    private static bool IsSameTag(XElement existing, XElement inherited)
    {
        foreach (string key in new[] { "name", "cref" })
        {
            string? inheritedKey = (string?)inherited.Attribute(key);
            if (inheritedKey is not null) return (string?)existing.Attribute(key) == inheritedKey;
        }

        return true;
    }

    private static IEnumerable<ISymbol> GetInheritanceCandidates(ISymbol symbol)
    {
        switch (symbol)
        {
            case INamedTypeSymbol type:
                if (type.BaseType is not null) yield return type.BaseType;
                foreach (var @interface in type.Interfaces) yield return @interface;
                yield break;

            case IMethodSymbol { MethodKind: MethodKind.Constructor } constructor:
                var baseConstructors = constructor.ContainingType.BaseType?.InstanceConstructors ?? [];
                foreach (var candidate in baseConstructors)
                {
                    if (candidate.Parameters.Length == constructor.Parameters.Length &&
                        candidate.Parameters
                            .Zip(constructor.Parameters, (first, second) => SymbolEqualityComparer.Default.Equals(first.Type, second.Type))
                            .All(same => same))
                        yield return candidate;
                }
                yield break;

            case IMethodSymbol method:
                if (method.OverriddenMethod is not null) yield return method.OverriddenMethod;
                foreach (var member in method.ExplicitInterfaceImplementations) yield return member;
                break;

            case IPropertySymbol property:
                if (property.OverriddenProperty is not null) yield return property.OverriddenProperty;
                foreach (var member in property.ExplicitInterfaceImplementations) yield return member;
                break;

            case IEventSymbol @event:
                if (@event.OverriddenEvent is not null) yield return @event.OverriddenEvent;
                foreach (var member in @event.ExplicitInterfaceImplementations) yield return member;
                break;

            default:
                yield break;
        }

        // The interface members implemented implicitly.
        var containingType = symbol.ContainingType;
        if (containingType is null || containingType.TypeKind == TypeKind.Interface) yield break;

        foreach (var @interface in containingType.AllInterfaces)
        {
            foreach (var member in @interface.GetMembers(symbol.Name))
            {
                var implementation = containingType.FindImplementationForInterfaceMember(member);
                if (SymbolEqualityComparer.Default.Equals(implementation, symbol)) yield return member;
            }
        }
    }
}
