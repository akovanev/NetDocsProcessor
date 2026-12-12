using Akov.NetDocsProcessor.Input;
using Microsoft.CodeAnalysis;

namespace Akov.NetDocsProcessor.Metadata;

internal static class Visibility
{
    public static bool IsVisible(Accessibility accessibility, AccessLevel accessLevel)
        => accessLevel switch
        {
            AccessLevel.Public => accessibility is Accessibility.Public,
            AccessLevel.Protected => accessibility is Accessibility.Public
                or Accessibility.Protected
                or Accessibility.ProtectedOrInternal,
            AccessLevel.Internal => accessibility is Accessibility.Public
                or Accessibility.Internal
                or Accessibility.ProtectedOrInternal,
            AccessLevel.ProtectedInternal => accessibility is Accessibility.Public
                or Accessibility.Protected
                or Accessibility.Internal
                or Accessibility.ProtectedOrInternal
                or Accessibility.ProtectedAndInternal,
            AccessLevel.Private => true,
            _ => throw new InvalidOperationException(
                $"Method {nameof(IsVisible)} is not defined for {nameof(AccessLevel)} {accessLevel}")
        };

    /// <summary>A nested type is visible only when all the containing types are visible too.</summary>
    public static bool IsVisible(INamedTypeSymbol type, AccessLevel accessLevel)
    {
        for (INamedTypeSymbol? current = type; current is not null; current = current.ContainingType)
        {
            if (!IsVisible(current.DeclaredAccessibility, accessLevel)) return false;
        }

        return true;
    }

    public static AccessLevel ToAccessLevel(Accessibility accessibility)
        => accessibility switch
        {
            Accessibility.Public => AccessLevel.Public,
            Accessibility.Internal => AccessLevel.Internal,
            Accessibility.Protected => AccessLevel.Protected,
            Accessibility.ProtectedOrInternal => AccessLevel.ProtectedInternal,
            _ => AccessLevel.Private
        };
}
