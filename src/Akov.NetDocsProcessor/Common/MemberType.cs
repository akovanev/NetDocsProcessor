namespace Akov.NetDocsProcessor.Common;

/// <summary>
/// The kind of a type member.
/// </summary>
public enum MemberType
{
    /// <summary>An instance or static constructor.</summary>
    Constructor,

    /// <summary>A field or constant.</summary>
    Field,

    /// <summary>A property or indexer.</summary>
    Property,

    /// <summary>A method.</summary>
    Method,

    /// <summary>An event.</summary>
    Event,

    /// <summary>A user-defined operator or conversion.</summary>
    Operator
}
