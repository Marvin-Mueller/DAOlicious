using System.Globalization;
using DAOlicious.Web.News;

namespace DAOlicious.Web.Articles;

/// <summary>
/// Reads one article file (ADR 0041): the news fragments' layout (<see cref="SectionedFile"/>),
/// front matter <c>id</c>, <c>topics</c>, <c>sources</c> (space-separated) and <c>reviewed</c>
/// (<c>yyyy-MM</c>), then per language a <c># Title</c> line, a <c>short:</c> line and the body.
/// </summary>
public static class ArticleFile
{
    /// <summary>Languages every article has; the others fall back (<see cref="ArticleCatalog"/>).</summary>
    public static IReadOnlyList<string> Languages { get; } = ["de", "en", "es"];

    /// <summary>Most words of body per language: articles stay short (ADR 0041).</summary>
    public const int MaxWords = 180;

    /// <summary>Most words of a technique how-to per language: three to five short steps (docs/features/techniques.md).</summary>
    public const int MaxTechniqueWords = 120;

    /// <summary>Parses <paramref name="text"/>; throws <see cref="FormatException"/> naming the file.</summary>
    public static Article Parse(string name, string text)
    {
        var file = SectionedFile.Read(text);
        var id = file.Meta.GetValueOrDefault("id", "");
        if (id != name)
        {
            throw new FormatException($"Articles/{name}.md: id \"{id}\" must equal the file name");
        }

        if (!DateOnly.TryParseExact(file.Meta.GetValueOrDefault("reviewed", ""), "yyyy-MM", CultureInfo.InvariantCulture, DateTimeStyles.None, out var reviewed))
        {
            throw new FormatException($"Articles/{name}.md: reviewed must be a month (yyyy-MM)");
        }

        var texts = new Dictionary<string, ArticleText>(StringComparer.OrdinalIgnoreCase);
        foreach (var code in Languages)
        {
            texts[code] = file.Sections.TryGetValue(code, out var lines)
                ? Section(lines) ?? throw new FormatException($"Articles/{name}.md: {code} needs a \"# \" title, a \"short:\" line and a body")
                : throw new FormatException($"Articles/{name}.md: missing text for {code}");
        }

        var kind = file.Meta.GetValueOrDefault("kind", Article.Knowledge);
        if (kind is not (Article.Knowledge or Article.Technique))
        {
            throw new FormatException($"Articles/{name}.md: kind must be {Article.Knowledge} or {Article.Technique}");
        }

        // A how-to that only says how to handle food in the pan is the app's own kitchen advice
        // and needs no source; background knowledge always does (docs/features/techniques.md, decision 3).
        var topics = Words(file.Meta.GetValueOrDefault("topics", ""));
        var sources = Words(file.Meta.GetValueOrDefault("sources", ""));
        return topics.Count == 0 || (sources.Count == 0 && kind == Article.Knowledge)
            ? throw new FormatException($"Articles/{name}.md: needs at least one topic and, as knowledge, one source")
            : new Article(id, topics, sources, reviewed, texts, kind);
    }

    private static ArticleText? Section(IReadOnlyList<string> lines) =>
        Heading(lines) is var (title, shortTitle, body) && body.Count > 0 ? new ArticleText(title, shortTitle, body) : null;

    /// <summary>
    /// The head of a language section shared by articles and course paths (docs/features/course-paths.md): the
    /// <c># Title</c> line, the <c>short:</c> line and the body lines after them (leading and
    /// trailing blank lines dropped); null when the title or the short title is missing.
    /// </summary>
    internal static (string Title, string ShortTitle, List<string> Body)? Heading(IReadOnlyList<string> lines)
    {
        string? title = null, shortTitle = null;
        var body = new List<string>();
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (title is null && line.StartsWith("# ", StringComparison.Ordinal))
            {
                title = line[2..].Trim();
            }
            else if (shortTitle is null && line.StartsWith("short:", StringComparison.Ordinal))
            {
                shortTitle = line[6..].Trim();
            }
            else if (title is not null && (line.Length > 0 || body.Count > 0))
            {
                body.Add(raw.TrimEnd());
            }
        }

        while (body.Count > 0 && body[^1].Length == 0)
        {
            body.RemoveAt(body.Count - 1);
        }

        return title is { Length: > 0 } && shortTitle is { Length: > 0 } ? (title, shortTitle, body) : null;
    }

    private static List<string> Words(string value) => [.. value.Split(' ', StringSplitOptions.RemoveEmptyEntries)];
}
