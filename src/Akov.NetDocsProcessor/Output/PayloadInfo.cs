using Akov.NetDocsProcessor.Input;

namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// The modifiers of a type or a member.
/// </summary>
public class PayloadInfo
{
    // Base

    /// <summary>The declared accessibility.</summary>
    public AccessLevel AccessLevel { get; set; }

    /// <summary>Whether the element is abstract. True for interface members without an implementation.</summary>
    public bool IsAbstract { get; set; }

    /// <summary>Whether the member overrides a base member.</summary>
    public bool IsOverride { get; set; }

    /// <summary>Whether the element is sealed.</summary>
    public bool IsSealed { get; set; }

    /// <summary>Whether the element is static.</summary>
    public bool IsStatic { get; set; }

    /// <summary>Whether the member is virtual.</summary>
    public bool IsVirtual { get; set; }

    // Type

    /// <summary>Whether the type is generic.</summary>
    public bool IsGenericType { get; set; }

    /// <summary>Whether the type is a readonly struct.</summary>
    public bool IsReadOnlyType { get; set; }

    // Field

    /// <summary>Whether the field is a constant.</summary>
    public bool IsConst { get; set; }

    /// <summary>Whether the field is readonly.</summary>
    public bool IsReadOnlyField { get; set; }

    // Method

    /// <summary>Whether the method is compiled as an async state machine.</summary>
    public bool? IsAsync { get; set; }

    /// <summary>Whether the method is an extension method.</summary>
    public bool? IsExtensionMethod { get; set; }

    /// <summary>Whether the method is generic.</summary>
    public bool? IsGenericMethod { get; set; }

    /// <summary>Whether the method is a readonly struct member.</summary>
    public bool? IsReadOnlyMethod { get; set; }

    // Property

    /// <summary>Whether the property has a getter visible for the requested access level.</summary>
    public bool? HasGetMethod { get; set; }

    /// <summary>Whether the property has a setter visible for the requested access level.</summary>
    public bool? HasSetMethod { get; set; }

    /// <summary>Whether the property setter is init-only.</summary>
    public bool? IsInitOnly { get; set; }

    /// <summary>Whether the property is an indexer.</summary>
    public bool? IsIndexer { get; set; }

    /// <summary>Whether the property or field is required.</summary>
    public bool? IsRequired { get; set; }
}
