namespace Akov.NetDocsProcessor.Extensions;

/// <summary>
/// String helpers for working with the page urls.
/// </summary>
public static class StringExtensions
{
    /// <summary>
    /// Removes the root and the separator after it from the beginning of the resource.
    /// </summary>
    /// <param name="resource">The resource name or url.</param>
    /// <param name="root">The root to remove.</param>
    /// <returns>The resource without the root.</returns>
    public static string TrimRoot(this string resource, string root)
        => root.Length > 0 && resource.StartsWith(root, StringComparison.Ordinal) && resource.Length > root.Length
            ? resource[(root.Length + 1)..]
            : resource;

    /// <summary>
    /// Returns the part of the resource after the last delimiter.
    /// </summary>
    /// <param name="resource">The resource name or url.</param>
    /// <param name="delimiter">The delimiter.</param>
    /// <returns>The last segment of the resource.</returns>
    public static string TrimBeforeLast(this string resource, char delimiter = '.')
    {
        int lastIndex = resource.LastIndexOf(delimiter);
        return resource[(lastIndex + 1)..];
    }
}
