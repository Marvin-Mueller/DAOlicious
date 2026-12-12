using DAOlicious.Domain;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Articles;

/// <summary>
/// The cooking course paths (docs/features/course-paths.md), embedded like the articles and read once: by id, by
/// diet and per language with the articles' fallbacks (Swiss variants read German with ss).
/// Every read step must name an existing article; a malformed file stops the start (the tests
/// catch it first).
/// </summary>
public sealed class CoursePathCatalog
{
    private const string Prefix = "DAOlicious.Web.CoursePaths.";
    private static readonly Lazy<CoursePathCatalog> SharedInstance = new(() => Load(Embedded(), ArticleCatalog.Shared));

    private CoursePathCatalog(IReadOnlyList<CoursePath> all)
    {
        All = all;
    }

    /// <summary>The catalog built from the embedded files.</summary>
    public static CoursePathCatalog Shared => SharedInstance.Value;

    /// <summary>Every path, by id.</summary>
    public IReadOnlyList<CoursePath> All { get; }

    /// <summary>The path with this id, or null.</summary>
    public CoursePath? Find(string? id) => All.FirstOrDefault(p => p.Id == id);

    /// <summary>The paths an elimination phase of this diet links (docs/features/course-paths.md point 4).</summary>
    public IEnumerable<CoursePath> For(EliminationDiet diet) => All.Where(p => p.For == diet);

    /// <summary>Link to a path page, with the page to return to.</summary>
    public static string Href(string id, string? returnUrl) =>
        "/knowledge/course/" + Uri.EscapeDataString(id) + (string.IsNullOrEmpty(returnUrl) ? "" : "?returnUrl=" + Uri.EscapeDataString(returnUrl));

    /// <summary>The text of a path in a UI language, with the articles' fallbacks.</summary>
    public static CoursePathText Text(CoursePath path, UiLanguage language)
    {
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(language);
        return path.Texts.GetValueOrDefault(language.Code) ?? language.BaseLanguage switch
        {
            "de" => Swiss(path.Texts["de"]),
            var code => path.Texts.GetValueOrDefault(code) ?? path.Texts["en"],
        };
    }

    /// <summary>Builds a catalog from path files (name, text); throws <see cref="FormatException"/> for a read step without its article.</summary>
    public static CoursePathCatalog Load(IEnumerable<(string Name, string Text)> files, ArticleCatalog articles)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(articles);
        var paths = files.Select(f => CoursePathFile.Parse(f.Name, f.Text)).OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
        foreach (var path in paths)
        {
            if (path.Steps.FirstOrDefault(s => s.Article is not null && articles.Find(s.Article) is null) is { } missing)
            {
                throw new FormatException($"Articles/Paths/{path.Id}.md: unknown article \"{missing.Article}\"");
            }
        }

        return new CoursePathCatalog(paths);
    }

    private static CoursePathText Swiss(CoursePathText de) => new(
        Ss(de.Title), Ss(de.ShortTitle), [.. de.Intro.Select(Ss)], [.. de.Why.Select(Ss)]);

    private static string Ss(string text) => text.Replace("\u00DF", "ss", StringComparison.Ordinal);

    private static IEnumerable<(string, string)> Embedded()
    {
        var assembly = typeof(CoursePathCatalog).Assembly;
        foreach (var name in assembly.GetManifestResourceNames().Where(n => n.StartsWith(Prefix, StringComparison.Ordinal) && n.EndsWith(".md", StringComparison.Ordinal)))
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            using var reader = new StreamReader(stream);
            yield return (name[Prefix.Length..^3], reader.ReadToEnd());
        }
    }
}
