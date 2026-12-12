namespace Akov.NetDocsProcessor.Common;

/// <summary>
/// The kind of a documented element.
/// </summary>
public enum ElementType
{
    /// <summary>A namespace.</summary>
    Namespace,

    /// <summary>A class.</summary>
    Class,

    /// <summary>An interface.</summary>
    Interface,

    /// <summary>A record class.</summary>
    Record,

    /// <summary>A struct. Record structs are reported as structs.</summary>
    Struct,

    /// <summary>An enumeration.</summary>
    Enum,

    /// <summary>A delegate.</summary>
    Delegate
}
