using System.Globalization;
using System.Text;
using DAOlicious.Data;
using DAOlicious.Web.Components.UI;

namespace DAOlicious.Web.Recipes;

/// <summary>
/// Which ingredient lines a preparation step mentions, so the cooking mode can show them
/// (with their substitute) next to the step (docs/features/cooking-mode.md). Compares the line's item and canonical
/// name with the words of the step: case- and accent-insensitive, plural endings and the
/// start of compounds allowed ("Zwiebeln" in "Zwiebelwürfel"). Presentation only: plain string
/// matching on stored data, no knowledge-base lookup. A step that names no line shows none.
/// </summary>
public static class StepIngredients
{
    /// <summary>Shortest name that may match as the start of a longer word ("Ei" must not match "Eis").</summary>
    private const int MinStemLength = 4;

    /// <summary>
    /// Indexes into <paramref name="ingredients"/> of the lines the step mentions, in list order.
    /// A word that names one line exactly ("TOMATENMARK") does not also count as the start of
    /// another line's name ("TOMATEN"); only words without an exact match fall back to prefixes.
    /// </summary>
    public static IReadOnlyList<int> For(string step, IReadOnlyList<RecipeIngredientDto> ingredients)
    {
        ArgumentNullException.ThrowIfNull(step);
        ArgumentNullException.ThrowIfNull(ingredients);

        var heads = ingredients.Select(line => Names(line).Select(Head).OfType<string>().ToList()).ToList();
        var found = new SortedSet<int>();
        foreach (var word in Words(step))
        {
            var exact = Matching(heads, head => word == head || word == Stem(head));
            var hits = exact.Count > 0
                ? exact
                : Matching(heads, head => Stem(head) is { Length: >= MinStemLength } stem && word.StartsWith(stem, StringComparison.Ordinal));
            found.UnionWith(hits);
        }

        return [.. found];
    }

    private static List<int> Matching(List<List<string>> heads, Func<string, bool> test) =>
        [.. heads.Select((names, i) => (names, i)).Where(x => x.names.Any(test)).Select(x => x.i)];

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

    /// <summary>The name's last word is its head ("frische Petersilie" → "PETERSILIE"); null for an empty name.</summary>
    private static string? Head(string name)
    {
        var words = Words(IngredientMarks.Normalize(name));
        return words.Count == 0 ? null : words[^1];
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
