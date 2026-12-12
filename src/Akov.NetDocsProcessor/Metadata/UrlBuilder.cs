using System.Text;
using Microsoft.CodeAnalysis;

namespace Akov.NetDocsProcessor.Metadata;

/// <summary>
/// Builds the last segment of the member page urls, e.g. <c>addtraveler-1-t-dictionary-2-int32</c>.
/// </summary>
internal static class UrlBuilder
{
    public static string GetMemberSlug(ISymbol symbol)
    {
        switch (symbol)
        {
            case IMethodSymbol { MethodKind: MethodKind.StaticConstructor }:
                return "cctor";
            case IMethodSymbol { MethodKind: MethodKind.Constructor } constructor:
                return WithParameters("ctor", constructor.Parameters);
            case IMethodSymbol method:
                string name = Normalize(method.Name).ToLowerInvariant();
                if (method.IsGenericMethod) name = $"{name}-{method.TypeParameters.Length}";
                return WithParameters(name, method.Parameters);
            case IPropertySymbol { IsIndexer: true } indexer:
                return WithParameters(indexer.MetadataName, indexer.Parameters);
            default:
                return Normalize(symbol.Name);
        }
    }

    private static string WithParameters(string name, IEnumerable<IParameterSymbol> parameters)
    {
        var slugs = parameters.Select(p => GetTypeSlug(p.Type)).ToList();
        return slugs.Count == 0 ? name : $"{name}-{string.Join("-", slugs)}";
    }

    private static string GetTypeSlug(ITypeSymbol type)
        => type switch
        {
            IArrayTypeSymbol array => $"{GetTypeSlug(array.ElementType)}-array",
            IPointerTypeSymbol pointer => $"{GetTypeSlug(pointer.PointedAtType)}-pointer",
            _ => Normalize(string.IsNullOrEmpty(type.MetadataName) ? type.Name : type.MetadataName).ToLowerInvariant()
        };

    private static string Normalize(string name)
    {
        var builder = new StringBuilder(name.Length);
        foreach (char c in name)
            builder.Append(char.IsLetterOrDigit(c) || c is '_' or '-' ? c : '-');

        return builder.ToString();
    }
}
