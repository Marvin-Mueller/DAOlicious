namespace DAOlicious.Web.Articles;

/// <summary>
/// A knowledge article (ADR 0041): short, sourced background behind the stored reasons
/// ("why aged cheese?", "what is DAO?"). Read from <c>Articles/&lt;id&gt;.md</c>.
/// </summary>
/// <param name="Id">File name without extension, also the URL: <c>/knowledge/&lt;id&gt;</c>.</param>
/// <param name="Topics">Keys of the stored reasons it explains (<see cref="ArticleTopics"/>).</param>
/// <param name="Sources">Ids in <c>Articles/sources.json</c>, in the order they are listed.</param>
/// <param name="Reviewed">Month of the last check against the sources (day is always 1).</param>
/// <param name="Texts">Text per language code (de, en, es).</param>
/// <param name="Kind">
/// <see cref="Knowledge"/> (sourced background) or <see cref="Technique"/> (a kitchen how-to
/// opened from a cooking step, docs/features/techniques.md: shorter, sources only when it says something about
/// food safety or an intolerance).
/// </param>
public sealed record Article(
    string Id,
    IReadOnlyList<string> Topics,
    IReadOnlyList<string> Sources,
    DateOnly Reviewed,
    IReadOnlyDictionary<string, ArticleText> Texts,
    string Kind = Article.Knowledge)
{
    /// <summary>Kind of a sourced background article.</summary>
    public const string Knowledge = "knowledge";

    /// <summary>Kind of a kitchen how-to (docs/features/techniques.md).</summary>
    public const string Technique = "technique";

    /// <summary>Most words of body per language for this kind.</summary>
    public int MaxWords => Kind == Technique ? ArticleFile.MaxTechniqueWords : ArticleFile.MaxWords;
}

/// <summary>One language of an article: title, short title for tight places, body lines.</summary>
public sealed record ArticleText(string Title, string ShortTitle, IReadOnlyList<string> Body)
{
    /// <summary>Words in the body (the length limit and the reading time count these).</summary>
    public int Words => Body.Sum(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries).Count(w => w != "-"));

    /// <summary>Reading time in whole minutes at about 180 words a minute, at least one.</summary>
    public int Minutes => Math.Max(1, (int)Math.Ceiling(Words / 180.0));
}

/// <summary>A public source an article relies on (<c>Articles/sources.json</c>).</summary>
public sealed record ArticleSource(string Id, string Author, string Title, string Publisher, int? Year, string Url)
{
    /// <summary>What comes before the title in the list: "Author: ".</summary>
    public string Lead => $"{Author}: ";

    /// <summary>What follows the title: ". Publisher, Year."</summary>
    public string Tail => Year is { } year ? $". {Publisher}, {year}." : $". {Publisher}.";
}
