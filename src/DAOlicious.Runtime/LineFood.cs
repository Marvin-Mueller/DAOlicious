using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <summary>
/// The food of an ingredient line without the preparation behind it, for notes that list several
/// foods with commas: "Knoblauchzehen, fein gehackt" and "Zwiebeln, gewürfelt" would read as four.
/// Not for the shopping list: there the preparation can matter for what to buy.
/// </summary>
internal static partial class LineFood
{
    private const int ShortestStem = 4;

    /// <summary>
    /// "Zwiebeln (rot), gewürfelt" → "Zwiebeln". A part behind a comma or in brackets stays when the rated
    /// food (<see cref="RecipeIngredientDto.CanonicalName"/>) has one of its words ("Tomaten, getrocknet"):
    /// it then says which food this is. A line of several foods stays whole.
    /// </summary>
    public static string Of(RecipeIngredientDto line)
    {
        var name = ShoppingList.NameOf(line);
        // A translated item is already the bare food, and the rated name is in another language.
        if (!string.IsNullOrWhiteSpace(line.Item) || string.IsNullOrWhiteSpace(line.CanonicalName)
            || SeveralFoods().IsMatch(line.CanonicalName))
        {
            return name;
        }

        var rated = WordsOf(line.CanonicalName);
        var end = 0;
        foreach (Match part in Parts().Matches(name))
        {
            if (end == 0 ? !IsAside(part.Value) : WordsOf(part.Value).Any(word => rated.Any(r => SameStem(word, r))))
            {
                end = part.Index + part.Length;
            }
        }

        return end == 0 ? name : name[..end].TrimEnd();
    }

    private static bool IsAside(string part) => part.TrimStart(' ', ',') is "" or ['(', ..];

    private static string[] WordsOf(string text) => [.. Word().Matches(text).Select(m => m.Value)];

    /// <summary>"getrocknet" and "getrocknete", but not "in" and "Ingwer".</summary>
    private static bool SameStem(string a, string b) =>
        string.Equals(a, b, StringComparison.OrdinalIgnoreCase)
        || (Math.Min(a.Length, b.Length) >= ShortestStem
            && (a.StartsWith(b, StringComparison.OrdinalIgnoreCase) || b.StartsWith(a, StringComparison.OrdinalIgnoreCase)));

    /// <summary>
    /// The text up to the next comma or bracket, or one bracket. The comma in "1,5" and the bracket in
    /// "Paprikaschote(n)" are part of the word.
    /// </summary>
    [GeneratedRegex(@"\s*\([^()]*\)|,?(?:[^,(]|(?<=\d),(?=\d)|(?<=\w)\()+|,")]
    private static partial Regex Parts();

    [GeneratedRegex(@"\w+")]
    private static partial Regex Word();

    [GeneratedRegex(@"\s(?:und|oder|and|or)\s|[,&+/]", RegexOptions.IgnoreCase)]
    private static partial Regex SeveralFoods();
}
