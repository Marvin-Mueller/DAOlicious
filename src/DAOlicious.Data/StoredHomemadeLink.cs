namespace DAOlicious.Data;

/// <summary>
/// One homemade link of a household (ADR 0073): every recipe line of <see cref="CanonicalName"/>
/// counts as the household's recipe <see cref="RecipeId"/>. Written by the ingest
/// (<c>homemade.py</c>), only read here.
/// </summary>
/// <param name="CanonicalName">The ingredient as the household typed or picked it.</param>
/// <param name="RecipeId">The homemade recipe.</param>
/// <param name="Title">The homemade recipe's title, for the line link and the "Why?" text.</param>
public sealed record StoredHomemadeLink(string CanonicalName, string RecipeId, string Title)
{
    /// <summary>
    /// The key lines and links are compared by, as the ingest compares them (<c>_key</c> in
    /// <c>homemade.py</c>): inner spaces collapsed, case ignored (upper case, as the analyzers want).
    /// ß folds to SS as Python's <c>casefold</c> does, so "Weißbrot" and the Swiss "Weissbrot" meet.
    /// </summary>
    public static string Key(string? name) =>
        string.Join(' ', (name ?? "").Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant()
            .Replace("ß", "SS", StringComparison.Ordinal)
            .Replace("ẞ", "SS", StringComparison.Ordinal);
}
