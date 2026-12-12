using System.Text;
using Akov.NetDocsProcessor.Input;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Akov.NetDocsProcessor.Metadata;

/// <summary>
/// Produces the C# text for types and members.
/// </summary>
internal static class SignatureFormatter
{
    private const SymbolDisplayMiscellaneousOptions Misc =
        SymbolDisplayMiscellaneousOptions.UseSpecialTypes |
        SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers |
        SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier;

    private const SymbolDisplayParameterOptions Parameters =
        SymbolDisplayParameterOptions.IncludeType |
        SymbolDisplayParameterOptions.IncludeName |
        SymbolDisplayParameterOptions.IncludeParamsRefOut |
        SymbolDisplayParameterOptions.IncludeDefaultValue |
        SymbolDisplayParameterOptions.IncludeExtensionThis;

    /// <summary>A type as it is referenced in a signature: <c>Dictionary&lt;string, int&gt;?</c>.</summary>
    public static readonly SymbolDisplayFormat TypeReference = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: Misc);

    /// <summary>A type with its namespace: <c>System.Collections.Generic.Dictionary&lt;TKey, TValue&gt;</c>.</summary>
    public static readonly SymbolDisplayFormat QualifiedType = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

    private static readonly SymbolDisplayFormat TypeDeclaration = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters | SymbolDisplayGenericsOptions.IncludeVariance,
        miscellaneousOptions: Misc);

    private static readonly SymbolDisplayFormat TypeDeclarationWithConstraints = TypeDeclaration.WithGenericsOptions(
        SymbolDisplayGenericsOptions.IncludeTypeParameters |
        SymbolDisplayGenericsOptions.IncludeVariance |
        SymbolDisplayGenericsOptions.IncludeTypeConstraints);

    private static readonly SymbolDisplayFormat DelegateDeclaration = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters |
                         SymbolDisplayGenericsOptions.IncludeVariance |
                         SymbolDisplayGenericsOptions.IncludeTypeConstraints,
        delegateStyle: SymbolDisplayDelegateStyle.NameAndSignature,
        parameterOptions: Parameters,
        miscellaneousOptions: Misc);

    private static readonly SymbolDisplayFormat MemberDeclaration = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters |
                         SymbolDisplayGenericsOptions.IncludeVariance |
                         SymbolDisplayGenericsOptions.IncludeTypeConstraints,
        memberOptions: SymbolDisplayMemberOptions.IncludeParameters |
                       SymbolDisplayMemberOptions.IncludeModifiers |
                       SymbolDisplayMemberOptions.IncludeAccessibility |
                       SymbolDisplayMemberOptions.IncludeType |
                       SymbolDisplayMemberOptions.IncludeRef |
                       SymbolDisplayMemberOptions.IncludeConstantValue,
        delegateStyle: SymbolDisplayDelegateStyle.NameAndSignature,
        extensionMethodStyle: SymbolDisplayExtensionMethodStyle.StaticMethod,
        parameterOptions: Parameters,
        propertyStyle: SymbolDisplayPropertyStyle.NameOnly,
        kindOptions: SymbolDisplayKindOptions.IncludeMemberKeyword,
        miscellaneousOptions: Misc);

    private static readonly SymbolDisplayFormat MemberNameWithParameters = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypes,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        memberOptions: SymbolDisplayMemberOptions.IncludeParameters,
        extensionMethodStyle: SymbolDisplayExtensionMethodStyle.StaticMethod,
        parameterOptions: SymbolDisplayParameterOptions.IncludeType |
                          SymbolDisplayParameterOptions.IncludeName |
                          SymbolDisplayParameterOptions.IncludeParamsRefOut |
                          SymbolDisplayParameterOptions.IncludeExtensionThis,
        propertyStyle: SymbolDisplayPropertyStyle.NameOnly,
        miscellaneousOptions: Misc);

    private static readonly SymbolDisplayFormat MemberNameOnly = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameOnly,
        genericsOptions: SymbolDisplayGenericsOptions.None,
        memberOptions: SymbolDisplayMemberOptions.None,
        propertyStyle: SymbolDisplayPropertyStyle.NameOnly,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

    public static string Type(ITypeSymbol type) => type.ToDisplayString(TypeReference);

    /// <summary>The same format without the question marks of the nullable reference types.</summary>
    private static SymbolDisplayFormat For(SymbolDisplayFormat format, bool nullability)
        => nullability
            ? format
            : format.WithMiscellaneousOptions(
                format.MiscellaneousOptions & ~SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier);

    public static string MemberName(ISymbol member)
        => member is IMethodSymbol { MethodKind: MethodKind.Constructor or MethodKind.StaticConstructor }
            ? member.ContainingType.Name
            : member.ToDisplayString(MemberNameOnly);

    public static string MemberDisplayName(ISymbol member)
        => member.ToDisplayString(MemberNameWithParameters);

    /// <param name="type">The type.</param>
    /// <param name="nullability">
    /// When false the annotations of the nullable reference types are left out. Such a signature changes
    /// only when the compiled code is affected, which is what matters for the comparison of two versions.
    /// </param>
    public static string TypeSignature(INamedTypeSymbol type, bool nullability = true)
    {
        string Reference(ITypeSymbol symbol) => symbol.ToDisplayString(For(TypeReference, nullability));

        var kind = KindOf(type);
        var builder = new StringBuilder();
        builder.Append(Accessibility(type.DeclaredAccessibility)).Append(' ');

        if (kind == TypeKind.Delegate)
        {
            if (type.TypeKind == TypeKind.Delegate)
                return builder.Append("delegate ").Append(type.ToDisplayString(For(DelegateDeclaration, nullability))).ToString();

            // The framework is not resolved, so the declaration is composed from the Invoke method.
            var invoke = DelegateInvoke(type);
            string typeName = type.ToDisplayString(For(TypeDeclaration, nullability));
            string typeWithConstraints = type.ToDisplayString(For(TypeDeclarationWithConstraints, nullability));
            string delegateConstraints = typeWithConstraints.StartsWith(typeName, StringComparison.Ordinal)
                ? typeWithConstraints[typeName.Length..]
                : string.Empty;
            string parameters = invoke is null
                ? "()"
                : invoke.ToDisplayString(For(MemberNameWithParameters, nullability))[invoke.Name.Length..];
            string returnType = invoke is null || invoke.ReturnsVoid ? "void" : Reference(invoke.ReturnType);

            return builder.Append("delegate ").Append(returnType).Append(' ').Append(typeName)
                .Append(parameters).Append(delegateConstraints).ToString();
        }

        if (kind == TypeKind.Class)
        {
            if (type.IsStatic) builder.Append("static ");
            else if (type.IsAbstract) builder.Append("abstract ");
            else if (type.IsSealed) builder.Append("sealed ");
        }

        if (kind == TypeKind.Struct)
        {
            if (type.IsReadOnly) builder.Append("readonly ");
            if (type.IsRefLikeType) builder.Append("ref ");
        }

        builder.Append(kind switch
        {
            TypeKind.Interface => "interface",
            TypeKind.Enum => "enum",
            TypeKind.Struct => type.IsRecord ? "record struct" : "struct",
            _ => type.IsRecord ? "record" : "class"
        }).Append(' ');

        string name = type.ToDisplayString(For(TypeDeclaration, nullability));
        string withConstraints = type.ToDisplayString(For(TypeDeclarationWithConstraints, nullability));
        string constraints = withConstraints.StartsWith(name, StringComparison.Ordinal) ? withConstraints[name.Length..] : string.Empty;

        builder.Append(name);

        var bases = new List<string>();
        if (kind == TypeKind.Enum)
        {
            if (type.EnumUnderlyingType is { SpecialType: not SpecialType.System_Int32 } underlying)
                bases.Add(Reference(underlying));
        }
        else
        {
            if (type.BaseType is not null && !IsImplicitBase(type.BaseType))
                bases.Add(Reference(type.BaseType));
            bases.AddRange(DeclaredInterfaces(type).Select(Reference));
        }

        if (bases.Count > 0)
            builder.Append(" : ").Append(string.Join(", ", bases));

        return builder.Append(constraints).ToString();
    }

    /// <param name="member">The member.</param>
    /// <param name="accessLevel">The accessors that are not visible for the level are left out.</param>
    /// <param name="nullability">When false the annotations of the nullable reference types are left out.</param>
    public static string MemberSignature(ISymbol member, AccessLevel accessLevel, bool nullability = true)
    {
        string text = member.ToDisplayString(For(MemberDeclaration, nullability));

        if (member is IPropertySymbol property)
        {
            var accessors = new StringBuilder(" { ");
            AppendAccessor(accessors, property, property.GetMethod, "get", accessLevel);
            AppendAccessor(accessors, property, property.SetMethod,
                property.SetMethod is { IsInitOnly: true } ? "init" : "set", accessLevel);
            text += accessors.Append('}').ToString();

            if (property.IsRequired && !text.Contains("required ", StringComparison.Ordinal))
                text = InsertModifier(text, property.DeclaredAccessibility, "required");
        }

        return text;
    }

    /// <summary>The constraints of a type parameter as written after the colon, or null.</summary>
    public static string? Constraints(ITypeParameterSymbol typeParameter)
    {
        var parts = new List<string>();

        if (typeParameter.HasUnmanagedTypeConstraint) parts.Add("unmanaged");
        else if (typeParameter.HasValueTypeConstraint) parts.Add("struct");
        else if (typeParameter.HasReferenceTypeConstraint)
            parts.Add(typeParameter.ReferenceTypeConstraintNullableAnnotation == NullableAnnotation.Annotated ? "class?" : "class");

        if (typeParameter.HasNotNullConstraint) parts.Add("notnull");
        parts.AddRange(typeParameter.ConstraintTypes.Select(Type));
        if (typeParameter.HasConstructorConstraint) parts.Add("new()");
        if (typeParameter.AllowsRefLikeType) parts.Add("allows ref struct");

        return parts.Count == 0 ? null : string.Join(", ", parts);
    }

    public static string? DefaultValue(IParameterSymbol parameter)
    {
        if (!parameter.HasExplicitDefaultValue) return null;

        object? value = parameter.ExplicitDefaultValue;
        if (value is null)
            return parameter.Type.IsValueType && parameter.Type.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T
                ? "default"
                : "null";

        var enumType = parameter.Type.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T
            ? ((INamedTypeSymbol)parameter.Type).TypeArguments[0] as INamedTypeSymbol
            : parameter.Type as INamedTypeSymbol;

        if (enumType is { TypeKind: TypeKind.Enum } && EnumMemberName(enumType, value) is { } enumMember)
            return enumMember;

        return SymbolDisplay.FormatPrimitive(value, quoteStrings: true, useHexadecimalNumbers: false) ?? value.ToString();
    }

    private static string? EnumMemberName(INamedTypeSymbol enumType, object value)
    {
        var member = enumType.GetMembers().OfType<IFieldSymbol>()
            .FirstOrDefault(f => f.HasConstantValue && Equals(f.ConstantValue, value));
        return member is null ? null : $"{Type(enumType)}.{member.Name}";
    }

    public static string? ParameterModifier(IParameterSymbol parameter, bool isFirstOfExtension)
    {
        if (isFirstOfExtension) return "this";
        if (parameter.IsParams) return "params";

        return parameter.RefKind switch
        {
            RefKind.Ref => "ref",
            RefKind.Out => "out",
            RefKind.In => "in",
            RefKind.RefReadOnlyParameter => "ref readonly",
            _ => null
        };
    }

    /// <summary>
    /// The kind of a type. When the framework is not resolved, the compiler cannot tell an enum, a struct
    /// or a delegate from a class, so the kind is taken from the name of the base type.
    /// </summary>
    public static TypeKind KindOf(INamedTypeSymbol type)
    {
        if (type.TypeKind != TypeKind.Class || type.BaseType is not { TypeKind: TypeKind.Error } baseType)
            return type.TypeKind;

        if (baseType.ContainingNamespace?.Name != "System") return type.TypeKind;

        return baseType.Name switch
        {
            "Enum" => TypeKind.Enum,
            "ValueType" => TypeKind.Struct,
            "MulticastDelegate" or "Delegate" => TypeKind.Delegate,
            _ => type.TypeKind
        };
    }

    /// <summary>The Invoke method of a delegate, also when the framework is not resolved.</summary>
    public static IMethodSymbol? DelegateInvoke(INamedTypeSymbol type)
        => type.DelegateInvokeMethod ?? type.GetMembers("Invoke").OfType<IMethodSymbol>().FirstOrDefault();

    /// <summary>The interfaces of a type without the IEquatable the compiler adds to the records.</summary>
    public static IEnumerable<INamedTypeSymbol> DeclaredInterfaces(INamedTypeSymbol type)
        => type.Interfaces.Where(i => !(type.IsRecord
                                        && i is { Name: "IEquatable", TypeArguments.Length: 1 }
                                        && SymbolEqualityComparer.Default.Equals(i.TypeArguments[0], type)));

    public static bool IsImplicitBase(INamedTypeSymbol type)
    {
        if (type.SpecialType is SpecialType.System_Object or SpecialType.System_ValueType or SpecialType.System_Enum
            or SpecialType.System_MulticastDelegate or SpecialType.System_Delegate)
            return true;

        // The framework could be unresolved, then the special type is unknown.
        return type.ContainingNamespace?.Name == "System" &&
               type.Name is "Object" or "ValueType" or "Enum" or "MulticastDelegate" or "Delegate";
    }

    public static string Accessibility(Accessibility accessibility)
        => accessibility switch
        {
            Microsoft.CodeAnalysis.Accessibility.Public => "public",
            Microsoft.CodeAnalysis.Accessibility.Protected => "protected",
            Microsoft.CodeAnalysis.Accessibility.Internal => "internal",
            Microsoft.CodeAnalysis.Accessibility.ProtectedOrInternal => "protected internal",
            Microsoft.CodeAnalysis.Accessibility.ProtectedAndInternal => "private protected",
            _ => "private"
        };

    private static void AppendAccessor(
        StringBuilder builder, IPropertySymbol property, IMethodSymbol? accessor, string keyword, AccessLevel accessLevel)
    {
        if (accessor is null || !Visibility.IsVisible(accessor.DeclaredAccessibility, accessLevel)) return;

        if (accessor.DeclaredAccessibility != property.DeclaredAccessibility)
            builder.Append(Accessibility(accessor.DeclaredAccessibility)).Append(' ');

        builder.Append(keyword).Append("; ");
    }

    private static string InsertModifier(string text, Accessibility accessibility, string modifier)
    {
        string prefix = Accessibility(accessibility) + " ";
        return text.StartsWith(prefix, StringComparison.Ordinal)
            ? $"{prefix}{modifier} {text[prefix.Length..]}"
            : $"{modifier} {text}";
    }
}
