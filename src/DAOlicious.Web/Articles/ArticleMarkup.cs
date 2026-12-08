using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace DAOlicious.Web.Articles;

/// <summary>
/// Turns the small Markdown subset of an article body into HTML (ADR 0041): paragraphs
/// (separated by an empty line), lists (<c>- item</c>), numbered steps (<c>1. step</c>, for the
/// kitchen how-tos of docs/features/techniques.md) and <c>**bold**</c>. Everything is
/// HTML-encoded first, so nothing else from a file reaches the page. Pure.
/// </summary>
public static partial class ArticleMarkup
{
    /// <summary>HTML for the body lines of one language.</summary>
    public static string ToHtml(IEnumerable<string> body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var html = new StringBuilder();
        var paragraph = new List<string>();
        var list = new List<string>();
        var ordered = false;

        void Flush()
        {
            if (paragraph.Count > 0)
            {
                _ = html.Append("<p>").Append(Inline(string.Join(' ', paragraph))).Append("</p>");
                paragraph.Clear();
            }

            if (list.Count > 0)
            {
                _ = html.Append(ordered ? "<ol>" : "<ul>");
                foreach (var item in list)
                {
                    _ = html.Append("<li>").Append(Inline(item)).Append("</li>");
                }

                _ = html.Append(ordered ? "</ol>" : "</ul>");
                list.Clear();
            }
        }

        foreach (var raw in body)
        {
            var line = raw.Trim();
            var step = Step().Match(line);
            if (line.StartsWith("- ", StringComparison.Ordinal) || step.Success)
            {
                if (paragraph.Count > 0 || (list.Count > 0 && ordered != step.Success))
                {
                    Flush();
                }

                ordered = step.Success;
                list.Add(step.Success ? line[step.Length..].Trim() : line[2..].Trim());
            }
            else if (line.Length == 0)
            {
                Flush();
            }
            else if (list.Count > 0 && paragraph.Count == 0 && raw.StartsWith(' ', StringComparison.Ordinal))
            {
                list[^1] += " " + line; // continuation of a list item
            }
            else
            {
                if (list.Count > 0)
                {
                    Flush();
                }

                paragraph.Add(line);
            }
        }

        Flush();
        return html.ToString();
    }

    private static string Inline(string text) =>
        Bold().Replace(WebUtility.HtmlEncode(text), "<strong>$1</strong>");

    [GeneratedRegex(@"^\d{1,2}\. ")]
    private static partial Regex Step();

    [GeneratedRegex(@"\*\*(.+?)\*\*")]
    private static partial Regex Bold();
}
