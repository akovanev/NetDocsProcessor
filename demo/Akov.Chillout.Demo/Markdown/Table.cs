using System.Text;

namespace Akov.Chillout.Demo.Markdown;

public class Table
{
    public static string CreateHeaders(params string[] headers)
    {
        var sb = new StringBuilder();

        sb.Append('|');
        foreach (string header in headers)
        {
            sb.Append($" {header} |");
        }
        sb.AppendLine();

        sb.Append('|');
        foreach (string _ in headers)
        {
            sb.Append(" --- |");
        }
        sb.AppendLine();

        return sb.ToString();
    }

    public static string AddRow(params string[] newRow)
    {
        var sb = new StringBuilder();

        sb.Append('|');
        foreach (string cell in newRow)
        {
            sb.Append($" {cell.Replace("|", "\\|")} |");
        }
        sb.AppendLine();

        return sb.ToString();
    }
}
