using Akov.NetDocsProcessor.Common;

namespace Akov.NetDocsProcessor.Output;

/// <summary>
/// Represents a short page description.
/// </summary>
public class PageInfo
{
    /// <summary>
    /// The page display name.
    /// </summary>
    public required string DisplayName { get; set; }

    /// <summary>
    /// The page relative url. The segments are always separated with a forward slash.
    /// </summary>
    public required string Url { get; set; }

    /// <summary>
    /// Class or Interface or Delegate etc. Null for the members.
    /// </summary>
    public ElementType? ElementType { get; set; }
}
