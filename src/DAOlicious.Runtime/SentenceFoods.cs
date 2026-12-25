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

    /// <summary>
    /// Whether the dish covers all the person wrote: "Shakshuka" does for "Schnelle Shakshuka mit Feta", but
    /// "Pizza mit Tomatensauce" is not "Spaghetti mit Tomatensauce".
    /// </summary>
    public static bool IsAllOf(string? food, string title) =>
        SameDish(food, title) && !LongerWords(food!, ShortestLastPart).Except(LongerWords(title, ShortestLastPart)).Any();

    private static IEnumerable<string> TitleWords(string title) => LongerWords(title, ShortestFirstPart);

    private static IEnumerable<string> LongerWords(string text, int shortest)
    {
        var tokens = new SentenceTokens(text);
        return Enumerable.Range(0, tokens.Count).Select(i => tokens[i]).Where(w => w.Length >= shortest);
    }
}
