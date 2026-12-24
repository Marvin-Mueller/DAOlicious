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
    /// it then says which food this is. The line stays whole when it has several foods, and when the rated
    /// name does not say so because it is a general one ("gemüse allgemein").
    /// </summary>
    public static string Of(RecipeIngredientDto line)
    {
        var name = ShoppingList.NameOf(line);
        // A translated item is already the bare food, and the rated name is in another language.
        if (!string.IsNullOrWhiteSpace(line.Item) || SeveralFoods().IsMatch(line.CanonicalName))
        {
            return name;
        }

        string[] rated = [.. RecipeSearch.Tokenize(line.CanonicalName)];
        var last = Parts().Matches(name)
            .LastOrDefault(part => RecipeSearch.Tokenize(part.Value).Any(word => rated.Any(r => SameStem(word, r))));
        return last is null ? name : name[..(last.Index + last.Length)].TrimEnd();
    }

    /// <summary>"getrocknet" and "getrocknete", but not "in" and "Ingwer".</summary>
    private static bool SameStem(string a, string b) =>
        string.Equals(a, b, StringComparison.Ordinal)
        || (Math.Min(a.Length, b.Length) >= ShortestStem
            && (a.StartsWith(b, StringComparison.Ordinal) || b.StartsWith(a, StringComparison.Ordinal)));

    /// <summary>
    /// The text up to the next comma or bracket, or one bracket. The comma in "1,5" and the bracket in
    /// "Paprikaschote(n)" are part of the word.
    /// </summary>
    [GeneratedRegex(@"\s*\([^()]*\)|,?(?:[^,(]|(?<=\d),(?=\d)|(?<=\w)\()+|,")]
    private static partial Regex Parts();

    [GeneratedRegex(@"\s(?:und|oder|and|or)\s|[,&+/]", RegexOptions.IgnoreCase)]
    private static partial Regex SeveralFoods();
}
