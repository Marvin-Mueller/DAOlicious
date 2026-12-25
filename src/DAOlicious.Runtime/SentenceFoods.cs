namespace DAOlicious.Data;

/// <summary>
/// Which words of a diary sentence are food: the household's ingredient names, also as the first or
/// last part of a longer word ("Tomatensuppe", "Käsebrot"), and the words of its dishes.
/// </summary>
/// <param name="ingredients">Ingredient names of the collection.</param>
/// <param name="dishes">Titles of the dishes planned or cooked lately.</param>
public sealed class SentenceFoods(IEnumerable<string> ingredients, IEnumerable<string> dishes)
{
    private const int ShortestFirstPart = 5;
    private const int ShortestLastPart = 4;

    private readonly HashSet<string> _names = [.. ingredients.Where(n => !n.Contains(' ', StringComparison.Ordinal)).Select(DiaryWords.Fold)];
    private readonly HashSet<string> _dishes = [.. dishes.SelectMany(TitleWords)];

    /// <summary>Whether a folded word is a food.</summary>
    public bool Contains(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        return _names.Contains(word)
            || _dishes.Contains(word)
            || _names.Any(n => (n.Length >= ShortestFirstPart && word.StartsWith(n, StringComparison.Ordinal))
                || (n.Length >= ShortestLastPart && word.EndsWith(n, StringComparison.Ordinal)));
    }

    /// <summary>Whether the person's words name this dish: they share one of its telling words.</summary>
    public static bool SameDish(string? food, string title) => food is not null && TitleWords(food).Intersect(TitleWords(title)).Any();

    private static IEnumerable<string> TitleWords(string title)
    {
        var tokens = new SentenceTokens(title);
        return Enumerable.Range(0, tokens.Count).Select(i => tokens[i]).Where(w => w.Length >= ShortestFirstPart);
    }
}
