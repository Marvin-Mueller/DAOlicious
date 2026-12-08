using System.Collections.Frozen;
using System.Text.Json;
using DAOlicious.Web.Localization;

namespace DAOlicious.Web.Articles;

/// <summary>
/// The knowledge articles (ADR 0041), embedded in the app and read once at startup: by id,
/// by topic and per language. de, en and es have their own text; the Swiss variants read
/// German with ss instead of ß (like the news), any other language English. A malformed
/// file stops the start (the tests catch it first).
/// </summary>
public sealed class ArticleCatalog
{
    private const string Prefix = "DAOlicious.Web.Articles.";
    private static readonly Lazy<ArticleCatalog> SharedInstance = new(() => Load(EmbeddedArticles(), ReadEmbedded(Prefix + "sources.json") ?? "[]"));
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly FrozenDictionary<string, Article> _byId;
    private readonly FrozenDictionary<string, Article> _byTopic;
    private readonly FrozenDictionary<string, ArticleSource> _sources;

    private ArticleCatalog(IReadOnlyList<Article> all, FrozenDictionary<string, Article> byTopic, FrozenDictionary<string, ArticleSource> sources)
    {
        All = all;
        _byId = all.ToFrozenDictionary(a => a.Id, StringComparer.Ordinal);
        _byTopic = byTopic;
        _sources = sources;
    }

    /// <summary>The catalog built from the embedded files.</summary>
    public static ArticleCatalog Shared => SharedInstance.Value;

    /// <summary>Every article in a fixed order: "How we rate" first, then by id.</summary>
    public IReadOnlyList<Article> All { get; }

    /// <summary>The article with this id, or null.</summary>
    public Article? Find(string? id) => id is not null && _byId.TryGetValue(id, out var a) ? a : null;

    /// <summary>The source with this id, or null.</summary>
    public ArticleSource? Source(string id) => _sources.GetValueOrDefault(id);

    /// <summary>The articles behind these topics: distinct, in the order of their first topic.</summary>
    public IReadOnlyList<Article> For(IEnumerable<string> topics)
    {
        ArgumentNullException.ThrowIfNull(topics);
        return [.. topics.Select(t => _byTopic.GetValueOrDefault(t)).OfType<Article>().Distinct()];
    }

    /// <summary>The text of an article in a UI language, with the fallbacks above.</summary>
    public static ArticleText Text(Article article, UiLanguage language)
    {
        ArgumentNullException.ThrowIfNull(article);
        ArgumentNullException.ThrowIfNull(language);
        return article.Texts.GetValueOrDefault(language.Code) ?? language.BaseLanguage switch
        {
            "de" => Swiss(article.Texts["de"]),
            var code => article.Texts.GetValueOrDefault(code) ?? article.Texts["en"],
        };
    }

    /// <summary>
    /// Builds a catalog from article files (name, text) and the sources file. Throws
    /// <see cref="FormatException"/> for an unknown topic or source, or a topic claimed twice.
    /// </summary>
    public static ArticleCatalog Load(IEnumerable<(string Name, string Text)> files, string sourcesJson)
    {
        ArgumentNullException.ThrowIfNull(files);
        var list = JsonSerializer.Deserialize<List<ArticleSource>>(sourcesJson, Json) ?? [];
        if (list.FirstOrDefault(s => string.IsNullOrWhiteSpace(s.Url) || !s.Url.StartsWith("https://", StringComparison.Ordinal)) is { } bad)
        {
            throw new FormatException($"Articles/sources.json: {bad.Id} needs a public https URL");
        }

        var sources = list.ToFrozenDictionary(s => s.Id, StringComparer.Ordinal);
        var articles = files.Select(f => ArticleFile.Parse(f.Name, f.Text))
            .OrderBy(a => a.Topics.Contains(ArticleTopics.Rating) ? 0 : 1)
            .ThenBy(a => a.Id, StringComparer.Ordinal)
            .ToList();
        var byTopic = new Dictionary<string, Article>(StringComparer.Ordinal);
        foreach (var article in articles)
        {
            foreach (var topic in article.Topics)
            {
                if (!ArticleTopics.IsKnown(topic))
                {
                    throw new FormatException($"Articles/{article.Id}.md: unknown topic \"{topic}\"");
                }

                if (!byTopic.TryAdd(topic, article))
                {
                    throw new FormatException($"Articles/{article.Id}.md: topic \"{topic}\" is already explained by {byTopic[topic].Id}");
                }
            }

            if (article.Sources.FirstOrDefault(s => !sources.ContainsKey(s)) is { } unknown)
            {
                throw new FormatException($"Articles/{article.Id}.md: unknown source \"{unknown}\"");
            }
        }

        return new ArticleCatalog(articles, byTopic.ToFrozenDictionary(StringComparer.Ordinal), sources);
    }

    private static ArticleText Swiss(ArticleText de) => new(
        Ss(de.Title),
        Ss(de.ShortTitle),
        [.. de.Body.Select(Ss)]);

    private static string Ss(string text) => text.Replace("\u00DF", "ss", StringComparison.Ordinal);

    private static IEnumerable<(string, string)> EmbeddedArticles() =>
        typeof(ArticleCatalog).Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(Prefix, StringComparison.Ordinal) && n.EndsWith(".md", StringComparison.Ordinal))
            .Select(n => (n[Prefix.Length..^3], ReadEmbedded(n) ?? ""));

    private static string? ReadEmbedded(string name)
    {
        using var stream = typeof(ArticleCatalog).Assembly.GetManifestResourceStream(name);
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
