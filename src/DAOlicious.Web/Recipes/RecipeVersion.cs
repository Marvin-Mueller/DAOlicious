using DAOlicious.Data;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Which text of a recipe a page shows, from <c>?fassung=</c> (ADR 0034, wish 43b): absent = the
/// best text (adapted if the party needs substitutes, else the household's base text, which is our
/// version where the household keeps one), <c>unsere</c> = our version as written, <c>original</c> =
/// the original as written. The recipe page, cooking mode and the forms posted from it pass the
/// same value, so every view shows the same text.
/// </summary>
public static class RecipeVersion
{
    /// <summary>The original as written.</summary>
    public const string Original = "original";

    /// <summary>Our version as written (no substitutes on top).</summary>
    public const string Ours = "unsere";

    /// <summary>The value as passed on in links and forms: <see cref="Original"/>, <see cref="Ours"/> or null.</summary>
    public static string? Normalize(string? raw) => raw switch
    {
        Original => Original,
        Ours => Ours,
        _ => null,
    };

    /// <summary>True when the text is shown as written, without the party's substitutes.</summary>
    public static bool AsWritten(string? raw) => Normalize(raw) is not null;

    /// <summary>
    /// The recipe's text for <paramref name="raw"/>: the original for <see cref="Original"/>, else the
    /// household's base text. Unevaluated, like <see cref="IRecipeQuery.GetById"/>.
    /// </summary>
    public static RecipeDetail? Load(IRecipeQuery query, string id, ContentLanguage? language, string? raw)
    {
        ArgumentNullException.ThrowIfNull(query);
        return Normalize(raw) == Original ? query.GetOriginal(id, language) : query.GetById(id, language);
    }
}
