using System.Globalization;
using System.Text;
using DAOlicious.Data;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Which ingredient lines a preparation step mentions, so the cooking mode can show them
/// (with their substitute) next to the step (ADR 0021). Compares the line's item and canonical
/// name with the words of the step: case- and accent-insensitive, plural endings and the
/// start of compounds allowed ("Zwiebeln" in "Zwiebelwürfel"). Presentation only: plain string
/// matching on stored data, no knowledge-base lookup. A step that names no line shows none.
/// </summary>
public static class StepIngredients
{
    /// <summary>Shortest name that may match as the start of a longer word ("Ei" must not match "Eis").</summary>
    private const int MinStemLength = 4;

    /// <summary>Indexes into <paramref name="ingredients"/> of the lines the step mentions, in list order.</summary>
    public static IReadOnlyList<int> For(string step, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(ingredients);

        var words = Words(step);
        var found = new List<int>();
        for (var i = 0; i < ingredients.Count; i++)
        {
            if (Names(ingredients[i]).Any(name => Mentions(words, name)))
            {
                found.Add(i);
            }
        }

        return found;
    }

    private static IEnumerable<string> Names(RecipeIngredientDto line)
    {
        if (!string.IsNullOrWhiteSpace(line.Item))
        {
            yield return line.Item;
        }

        if (!string.IsNullOrWhiteSpace(line.CanonicalName))
        {
            yield return line.CanonicalName;
        }
    }

    /// <summary>
    /// The name's last word is its head ("frische Petersilie" → "PETERSILIE"): a step mentions
    /// the line when one of its words is the head or starts with the head's stem.
    /// </summary>
    private static bool Mentions(IReadOnlyList<string> stepWords, string name)
    {
        var nameWords = Words(IngredientMarks.Normalize(name));
        if (nameWords.Count == 0)
        {
            return false;
        }

        var head = nameWords[^1];
        var stem = Stem(head);
        return stepWords.Any(word => word == head
            || (stem.Length >= MinStemLength && word.StartsWith(stem, StringComparison.Ordinal)));
    }

    /// <summary>Drops a plural or case ending: "ZWIEBELN" → "ZWIEBEL", "TOMATOES" → "TOMATO", "CEBOLLAS" → "CEBOLLA".</summary>
    private static string Stem(string word)
    {
        foreach (var ending in (ReadOnlySpan<string>)["ES", "EN", "N", "E", "S"])
        {
            if (word.Length - ending.Length >= MinStemLength && word.EndsWith(ending, StringComparison.Ordinal))
            {
                return word[..^ending.Length];
            }
        }

        return word;
    }

    /// <summary>Upper-case words without accents ("Crème fraîche" → "CREME", "FRAICHE").</summary>
    private static List<string> Words(string text)
    {
        var decomposed = text.ToUpperInvariant().Normalize(NormalizationForm.FormD);
        var plain = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(c);
            if (category != UnicodeCategory.NonSpacingMark)
            {
                _ = plain.Append(char.IsLetter(c) ? c : ' ');
            }
        }

        return [.. plain.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)];
    }
}
