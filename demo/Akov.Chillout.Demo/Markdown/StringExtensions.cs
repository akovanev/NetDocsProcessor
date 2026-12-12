using System.Text;

namespace Akov.Chillout.Demo.Markdown;

public static class StringExtensions
{
    public static string? WithoutNewLines(this string? source)
        => source is null ? null : string.Join(' ', source.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    public static StringBuilder AppendTextIfAny(this StringBuilder builder, string? text)
        => text is null ? builder : builder.AppendLine(text).AppendLine();

    public static StringBuilder ForEach<T>(this StringBuilder builder, IEnumerable<T> collection, Action<T> action)
    {
        foreach (var item in collection)
        {
            action(item);
        }
        return builder;
    }
}
