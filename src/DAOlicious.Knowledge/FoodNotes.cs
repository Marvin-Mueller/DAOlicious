using System.Text;
using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// What a recipe line says of each food of a line such as "Nudeln (glutenfrei) in Salzwasser". The
/// parser leaves notes in brackets and everything behind the name out of the canonical name, so
/// they are read from the original line: a note between two foods belongs to the food in front of
/// it, what stands behind the whole name to every food of the line.
/// </summary>
public static partial class FoodNotes
{
    /// <summary>
    /// One note per food, in the order of <paramref name="foods"/>, each in the words of the name.
    /// No notes at all when the line does not hold every word of the name, or the name not every
    /// food: the rest could belong to any food, and a "vegan" read for the wrong one would clear it.
    /// </summary>
    public static IReadOnlyList<string> Of(string canonicalName, string? rawText, IReadOnlyList<string> foods)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        ArgumentNullException.ThrowIfNull(foods);
        var none = foods.Select(_ => string.Empty).ToList();
        if (string.IsNullOrWhiteSpace(rawText) || Starts(canonicalName, foods) is not { } starts)
        {
            return none;
        }

        // Same length, so that positions fit both: a word of the name never comes from a bracket.
        var withoutBrackets = Brackets().Replace(rawText, m => new string(' ', m.Length));
        var notes = foods.Select(_ => new StringBuilder()).ToList();
        var owner = starts is [0, ..] ? 0 : -1; // a note in front of the first food may be another food's
        var end = 0;
        foreach (Match word in Words().Matches(canonicalName))
        {
            var at = IndexOfWord(withoutBrackets, word.Value, end);
            if (at < 0)
            {
                return none;
            }

            foreach (Match note in Brackets().Matches(rawText[end..at]))
            {
                _ = owner < 0 ? null : notes[owner].Append(' ').Append(note.Value);
            }

            owner = Math.Max(owner, starts.FindLastIndex(s => s <= word.Index));
            end = at + word.Length;
        }

        var behind = ", " + rawText[end..];
        return [.. notes.Select(n => n.Append(behind).ToString())];
    }

    /// <summary>
    /// Where each food begins in the name. Its words are looked for one by one, because a joiner
    /// between them may be gone ("mandeln geröstet und gesalzen"). Null when one is not there.
    /// </summary>
    private static List<int>? Starts(string canonicalName, IReadOnlyList<string> foods)
    {
        var starts = new List<int>();
        var end = 0;
        foreach (var food in foods)
        {
            var start = -1;
            foreach (Match word in Words().Matches(food))
            {
                var at = IndexOfWord(canonicalName, word.Value, end);
                if (at < 0)
                {
                    return null;
                }

                start = start < 0 ? at : start;
                end = at + word.Length;
            }

            starts.Add(Math.Max(start, 0));
        }

        return starts;
    }

    private static int IndexOfWord(string text, string word, int from)
    {
        for (var at = text.IndexOf(word, from, StringComparison.OrdinalIgnoreCase); at >= 0;
            at = text.IndexOf(word, at + 1, StringComparison.OrdinalIgnoreCase))
        {
            var end = at + word.Length;
            if ((at == 0 || !char.IsLetter(text[at - 1])) && (end == text.Length || !char.IsLetter(text[end])))
            {
                return at;
            }
        }

        return -1;
    }

    [GeneratedRegex(@"\([^)]*\)")]
    private static partial Regex Brackets();

    [GeneratedRegex(@"\S+")]
    private static partial Regex Words();
}
