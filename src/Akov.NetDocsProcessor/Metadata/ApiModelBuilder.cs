using Akov.NetDocsProcessor.Common;
using Akov.NetDocsProcessor.Extensions;
using Akov.NetDocsProcessor.Input;
using Akov.NetDocsProcessor.Output;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Akov.NetDocsProcessor.Metadata;

/// <summary>
/// Builds the output model from the symbols of an assembly.
/// </summary>
internal sealed class ApiModelBuilder
{
    private readonly IAssemblySymbol _assembly;
    private readonly AccessLevel _accessLevel;

    public ApiModelBuilder(IAssemblySymbol assembly, GenerationSettings settings)
    {
        _assembly = assembly;
        _accessLevel = settings.AccessLevel;
    }

    /// <summary>Every created element with the symbol it was created from, in the creation order.</summary>
    public List<(DocumentedElement Element, ISymbol Symbol)> Elements { get; } = new();

    public AssemblyDescription Build()
    {
        var result = new AssemblyDescription
        {
            Name = _assembly.Name,
            Version = GetVersion(),
            TargetFramework = GetAssemblyAttributeValue("TargetFrameworkAttribute")
        };

        var types = new List<INamedTypeSymbol>();
        CollectTypes(_assembly.GlobalNamespace, types);

        var namespaces = types
            .GroupBy(t => t.ContainingNamespace is { IsGlobalNamespace: false } ns ? ns.ToDisplayString() : string.Empty)
            .OrderBy(g => g.Key, StringComparer.Ordinal);

        foreach (var group in namespaces)
        {
            var namespaceDescription = new NamespaceDescription
            {
                Name = group.Key,
                Self = new PageInfo
                {
                    DisplayName = group.Key.Length == 0 ? "(global)" : group.Key,
                    Url = group.Key.Length == 0 ? "global" : group.Key.TrimRoot(_assembly.Name),
                    ElementType = ElementType.Namespace
                }
            };

            foreach (var type in group.OrderBy(SignatureFormatter.Type, StringComparer.Ordinal))
                namespaceDescription.Types.Add(CreateType(type, namespaceDescription.Self));

            result.Namespaces.Add(namespaceDescription);
        }

        return result;
    }

    private void CollectTypes(INamespaceSymbol @namespace, List<INamedTypeSymbol> types)
    {
        foreach (var type in @namespace.GetTypeMembers())
            CollectTypes(type, types);

        foreach (var child in @namespace.GetNamespaceMembers())
            CollectTypes(child, types);
    }

    private void CollectTypes(INamedTypeSymbol type, List<INamedTypeSymbol> types)
    {
        if (IsCompilerGenerated(type) || !Visibility.IsVisible(type, _accessLevel)) return;

        types.Add(type);
        foreach (var nested in type.GetTypeMembers())
            CollectTypes(nested, types);
    }

    private TypeDescription CreateType(INamedTypeSymbol type, PageInfo @namespace)
    {
        var kind = SignatureFormatter.KindOf(type);
        var elementType = kind switch
        {
            TypeKind.Delegate => ElementType.Delegate,
            TypeKind.Enum => ElementType.Enum,
            TypeKind.Interface => ElementType.Interface,
            TypeKind.Struct => ElementType.Struct,
            _ => type.IsRecord ? ElementType.Record : ElementType.Class
        };

        var description = new TypeDescription
        {
            ElementType = elementType,
            Name = type.MetadataName,
            FullName = type.ToDisplayString(SignatureFormatter.QualifiedType),
            CommentId = type.GetDocumentationCommentId() ?? $"T:{type.MetadataName}",
            Signature = SignatureFormatter.TypeSignature(type),
            CompatibilitySignature = SignatureFormatter.TypeSignature(type, nullability: false),
            Self = new PageInfo
            {
                DisplayName = SignatureFormatter.Type(type),
                Url = $"{@namespace.Url}/{GetNestedMetadataName(type)}",
                ElementType = elementType
            },
            Namespace = @namespace,
            PayloadInfo = new PayloadInfo
            {
                AccessLevel = Visibility.ToAccessLevel(type.DeclaredAccessibility),
                IsAbstract = type.IsAbstract,
                IsSealed = type.IsSealed,
                IsStatic = type.IsStatic,
                IsGenericType = type.IsGenericType,
                IsReadOnlyType = type.IsReadOnly
            },
            TypeParameters = type.TypeParameters.Select(CreateTypeParameter).ToList()
        };

        ApplyAttributes(description, type);
        Elements.Add((description, type));

        if (kind is not (TypeKind.Enum or TypeKind.Delegate))
        {
            if (type.BaseType is not null && !SignatureFormatter.IsImplicitBase(type.BaseType))
                description.BaseType = SignatureFormatter.Type(type.BaseType);

            description.Interfaces = SignatureFormatter.DeclaredInterfaces(type).Select(SignatureFormatter.Type).ToList();
        }

        switch (kind)
        {
            case TypeKind.Delegate:
                if (SignatureFormatter.DelegateInvoke(type) is { } invoke)
                {
                    description.Parameters = invoke.Parameters.Select(p => CreateParameter(p, false)).ToList();
                    description.ReturnType = invoke.ReturnsVoid ? "void" : SignatureFormatter.Type(invoke.ReturnType);
                }
                break;
            case TypeKind.Enum:
                AddEnumMembers(description, type);
                break;
            default:
                AddMembers(description, type);
                break;
        }

        return description;
    }

    private void AddEnumMembers(TypeDescription description, INamedTypeSymbol type)
    {
        foreach (var field in type.GetMembers().OfType<IFieldSymbol>().Where(f => f.HasConstantValue))
        {
            var member = new EnumMemberDescription
            {
                Name = field.Name,
                CommentId = field.GetDocumentationCommentId() ?? $"F:{field.Name}",
                Value = field.ConstantValue?.ToString(),
                Parent = description.Self
            };

            ApplyAttributes(member, field);
            description.EnumMembers.Add(member);
            Elements.Add((member, field));
        }
    }

    private void AddMembers(TypeDescription description, INamedTypeSymbol type)
    {
        var usedUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var symbol in type.GetMembers())
        {
            if (!Visibility.IsVisible(symbol.DeclaredAccessibility, _accessLevel) || IsCompilerGenerated(symbol)) continue;

            switch (symbol)
            {
                case IFieldSymbol:
                    description.Fields.Add(CreateMember(symbol, MemberType.Field, description, usedUrls));
                    break;
                case IPropertySymbol property:
                    if (type.IsRecord && property.Name == "EqualityContract") continue;
                    description.Properties.Add(CreateMember(symbol, MemberType.Property, description, usedUrls));
                    break;
                case IEventSymbol:
                    description.Events.Add(CreateMember(symbol, MemberType.Event, description, usedUrls));
                    break;
                case IMethodSymbol method:
                    switch (method.MethodKind)
                    {
                        case MethodKind.Constructor:
                        case MethodKind.StaticConstructor:
                            // Structs always expose the implicit parameterless constructor.
                            if (method.IsImplicitlyDeclared) continue;
                            description.Constructors.Add(CreateMember(symbol, MemberType.Constructor, description, usedUrls));
                            break;
                        case MethodKind.Ordinary:
                        case MethodKind.ExplicitInterfaceImplementation:
                            description.Methods.Add(CreateMember(symbol, MemberType.Method, description, usedUrls));
                            break;
                        case MethodKind.UserDefinedOperator:
                        case MethodKind.Conversion:
                            description.Operators.Add(CreateMember(symbol, MemberType.Operator, description, usedUrls));
                            break;
                    }
                    break;
            }
        }
    }

    private MemberDescription CreateMember(
        ISymbol symbol, MemberType memberType, TypeDescription parent, HashSet<string> usedUrls)
    {
        string folder = memberType == MemberType.Property ? "properties" : $"{memberType.ToString().ToLowerInvariant()}s";
        string slug = UrlBuilder.GetMemberSlug(symbol);
        string url = $"{parent.Self.Url}/{folder}/{slug}";

        // Overloads that differ only by the generic arguments get the same slug.
        for (int index = 2; !usedUrls.Add(url); index++)
            url = $"{parent.Self.Url}/{folder}/{slug}-{index}";

        var payload = new PayloadInfo
        {
            AccessLevel = Visibility.ToAccessLevel(symbol.DeclaredAccessibility),
            IsAbstract = symbol.IsAbstract,
            IsOverride = symbol.IsOverride,
            IsSealed = symbol.IsSealed,
            IsStatic = symbol.IsStatic,
            IsVirtual = symbol.IsVirtual
        };

        var description = new MemberDescription
        {
            MemberType = memberType,
            Name = SignatureFormatter.MemberName(symbol),
            CommentId = symbol.GetDocumentationCommentId() ?? $"{parent.CommentId}.{symbol.Name}",
            Signature = SignatureFormatter.MemberSignature(symbol, _accessLevel),
            CompatibilitySignature = SignatureFormatter.MemberSignature(symbol, _accessLevel, nullability: false),
            Self = new PageInfo { DisplayName = SignatureFormatter.MemberDisplayName(symbol), Url = url },
            Parent = parent.Self,
            PayloadInfo = payload
        };

        switch (symbol)
        {
            case IFieldSymbol field:
                description.ReturnType = SignatureFormatter.Type(field.Type);
                payload.IsConst = field.IsConst;
                payload.IsReadOnlyField = field.IsReadOnly;
                if (field.IsRequired) payload.IsRequired = true;
                break;
            case IMethodSymbol method:
                if (method.MethodKind is not (MethodKind.Constructor or MethodKind.StaticConstructor))
                    description.ReturnType = method.ReturnsVoid ? "void" : SignatureFormatter.Type(method.ReturnType);

                description.Parameters = method.Parameters
                    .Select((p, i) => CreateParameter(p, i == 0 && method.IsExtensionMethod))
                    .ToList();
                description.TypeParameters = method.TypeParameters.Select(CreateTypeParameter).ToList();
                payload.IsAsync = HasAttribute(method, "AsyncStateMachineAttribute")
                                  || HasAttribute(method, "AsyncIteratorStateMachineAttribute");
                payload.IsExtensionMethod = method.IsExtensionMethod;
                payload.IsGenericMethod = method.IsGenericMethod;
                payload.IsReadOnlyMethod = method.IsReadOnly;
                break;
            case IPropertySymbol property:
                description.ReturnType = SignatureFormatter.Type(property.Type);
                description.Parameters = property.Parameters.Select(p => CreateParameter(p, false)).ToList();
                payload.HasGetMethod = IsVisibleAccessor(property.GetMethod);
                payload.HasSetMethod = IsVisibleAccessor(property.SetMethod);
                payload.IsInitOnly = property.SetMethod is { IsInitOnly: true } && payload.HasSetMethod == true;
                payload.IsIndexer = property.IsIndexer;
                payload.IsRequired = property.IsRequired;
                break;
            case IEventSymbol @event:
                description.ReturnType = SignatureFormatter.Type(@event.Type);
                break;
        }

        ApplyAttributes(description, symbol);
        Elements.Add((description, symbol));
        return description;
    }

    private bool IsVisibleAccessor(IMethodSymbol? accessor)
        => accessor is not null && Visibility.IsVisible(accessor.DeclaredAccessibility, _accessLevel);

    private static ParameterInfo CreateParameter(IParameterSymbol parameter, bool isFirstOfExtension)
        => new()
        {
            Name = parameter.Name,
            Type = SignatureFormatter.Type(parameter.Type),
            Modifier = SignatureFormatter.ParameterModifier(parameter, isFirstOfExtension),
            IsOptional = parameter.HasExplicitDefaultValue,
            DefaultValue = SignatureFormatter.DefaultValue(parameter)
        };

    private static TypeParameterInfo CreateTypeParameter(ITypeParameterSymbol typeParameter)
        => new()
        {
            Name = typeParameter.Name,
            Constraints = SignatureFormatter.Constraints(typeParameter)
        };

    private static void ApplyAttributes(DocumentedElement element, ISymbol symbol)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            var attributeClass = attribute.AttributeClass;
            if (attributeClass is null || IsCompilerAttribute(attributeClass)) continue;

            string name = attributeClass.Name.EndsWith("Attribute", StringComparison.Ordinal) && attributeClass.Name.Length > 9
                ? attributeClass.Name[..^9]
                : attributeClass.Name;

            var arguments = new List<string>();
            foreach (var argument in attribute.ConstructorArguments)
                arguments.Add(FormatConstant(argument));
            foreach (var argument in attribute.NamedArguments)
                arguments.Add($"{argument.Key} = {FormatConstant(argument.Value)}");

            element.Attributes.Add(new AttributeInfo
            {
                Name = name,
                Text = arguments.Count == 0 ? $"[{name}]" : $"[{name}({string.Join(", ", arguments)})]"
            });

            if (attributeClass.Name == "ObsoleteAttribute" && attributeClass.ContainingNamespace?.Name == "System")
            {
                element.IsObsolete = true;
                element.ObsoleteMessage = attribute.ConstructorArguments.Length > 0
                    ? attribute.ConstructorArguments[0].Value as string
                    : null;
            }
        }
    }

    private static string FormatConstant(TypedConstant constant)
    {
        try
        {
            return constant.Kind == TypedConstantKind.Error ? "?" : constant.ToCSharpString();
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or NullReferenceException)
        {
            return "?";
        }
    }

    private static bool IsCompilerAttribute(INamedTypeSymbol attributeClass)
    {
        string @namespace = attributeClass.ContainingNamespace?.ToDisplayString() ?? string.Empty;

        return @namespace switch
        {
            "System.Runtime.CompilerServices" => true,
            "System.Diagnostics" => attributeClass.Name.StartsWith("Debugger", StringComparison.Ordinal),
            "Microsoft.CodeAnalysis" => attributeClass.Name == "EmbeddedAttribute",
            "System" => attributeClass.Name == "ParamArrayAttribute",
            "System.Reflection" => attributeClass.Name == "DefaultMemberAttribute",
            _ => false
        };
    }

    private static bool IsCompilerGenerated(ISymbol symbol)
    {
        if (symbol.IsImplicitlyDeclared && symbol is not IMethodSymbol) return true;
        if (symbol.Name.Contains('<') || symbol.Name.Contains('$')) return true;

        // The members generated by the compiler for the records and the closures are marked,
        // but a property is never marked itself, only its accessors and the backing field are.
        return symbol is not IPropertySymbol && HasAttribute(symbol, "CompilerGeneratedAttribute");
    }

    private static bool HasAttribute(ISymbol symbol, string attributeName)
        => symbol.GetAttributes().Any(a => a.AttributeClass?.Name == attributeName);

    private static string GetNestedMetadataName(INamedTypeSymbol type)
        => type.ContainingType is null
            ? type.MetadataName
            : $"{GetNestedMetadataName(type.ContainingType)}.{type.MetadataName}";

    private string? GetVersion()
    {
        string? informational = GetAssemblyAttributeValue("AssemblyInformationalVersionAttribute");
        if (!string.IsNullOrWhiteSpace(informational))
        {
            // The source revision is appended after the plus sign.
            int plus = informational.IndexOf('+');
            return plus > 0 ? informational[..plus] : informational;
        }

        return _assembly.Identity.Version.ToString();
    }

    private string? GetAssemblyAttributeValue(string attributeName)
        => _assembly.GetAttributes()
            .FirstOrDefault(a => a.AttributeClass?.Name == attributeName)
            ?.ConstructorArguments.FirstOrDefault().Value as string;
}
