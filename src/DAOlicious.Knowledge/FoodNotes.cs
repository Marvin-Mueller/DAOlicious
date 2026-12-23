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

        if (Locate(canonicalName, rawText) is not { Count: > 0 } words)
        {
            return none;
        }

        var notes = foods.Select(_ => new StringBuilder()).ToList();
        var owner = starts is [0, ..] ? 0 : -1; // a note in front of the first food may be another food's
        foreach (var word in words)
        {
            var food = Math.Max(owner, starts.FindLastIndex(s => s <= word.Index));
            owner = word.IsBehindJoiner ? food : owner;
            foreach (Match note in Brackets().Matches(rawText[word.From..word.At]))
            {
                _ = owner < 0 ? null : notes[owner].Append(' ').Append(note.Value);
            }

            owner = food;
        }

        var behind = ", " + rawText[words[^1].End..];
        return [.. notes.Select(n => n.Append(behind).ToString())];
    }

    /// <summary>
    /// The name cut behind every note in brackets, each section with the note that ends it and what
    /// stands behind the whole name. None when the line has no note inside the name or does not hold
    /// every word of it.
    /// </summary>
    public static IReadOnlyList<(string Name, string Note)> Sections(string canonicalName, string? rawText)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        if (string.IsNullOrWhiteSpace(rawText) || Locate(canonicalName, rawText) is not { Count: > 0 } words)
        {
            return [];
        }

        var sections = new List<(string Name, string Note)>();
        var start = 0;
        foreach (var word in words.Where(w => !w.IsBehindJoiner))
        {
            var note = string.Join(' ', Brackets().Matches(rawText[word.From..word.At]).Select(n => n.Value));
            if (note.Length > 0 && word.Index > start)
            {
                sections.Add((canonicalName[start..word.Index].Trim(), " " + note));
                start = word.Index;
            }
        }

        if (sections.Count == 0)
        {
            return [];
        }

        sections.Add((canonicalName[start..].Trim(), string.Empty));
        return [.. sections.Select(s => (s.Name, $"{s.Note}, {rawText[words[^1].End..]}"))];
    }

    /// <param name="Index">Where the word starts in the name.</param>
    /// <param name="From">Where the word in front of it ends in the line.</param>
    /// <param name="At">Where the word starts in the line.</param>
    /// <param name="End">Where the word ends in the line.</param>
    /// <param name="IsBehindJoiner">
    /// "Nudeln + 1 Pck. (glutenfrei) Tofu": what stands between a joining word and the next word is
    /// said of the food behind it.
    /// </param>
    private sealed record WrittenWord(int Index, int From, int At, int End, bool IsBehindJoiner);

    /// <summary>
    /// Every word of the name in the line, or null when one is not there. Ingest writes "+", "sowie"
    /// and other joining words as "und", behind an "ohne X" as "mit", so for those any of them counts.
    /// </summary>
    private static List<WrittenWord>? Locate(string canonicalName, string rawText)
    {
        var text = WithoutBrackets(rawText);
        var words = Words().Matches(canonicalName);
        var located = new List<WrittenWord>();
        var end = 0;
        var isBehindJoiner = false;
        for (var i = 0; i < words.Count; i++)
        {
            var isJoiner = words[i].Value is "und" or "&"
                || (words[i].Value is "mit" && i + 1 < words.Count && !Precedes(text, "mit", words[i + 1].Value, end));
            var (at, length) = isJoiner && i + 1 < words.Count
                ? JoinerBefore(text, words[i + 1].Value, end)
                : (IndexOfWord(text, words[i].Value, end), words[i].Length);
            if (at < 0)
            {
                return null;
            }

            located.Add(new(words[i].Index, end, at, at + length, isBehindJoiner));
            isBehindJoiner = isJoiner && length > 0;
            end = at + length;
        }

        return located;
    }

    /// <summary>Whether the line writes <paramref name="word"/> in front of <paramref name="next"/>.</summary>
    private static bool Precedes(string text, string word, string next, int from)
    {
        var at = IndexOfWord(text, word, from);
        var nextAt = IndexOfWord(text, next, from);
        return at >= 0 && (nextAt < 0 || at < nextAt);
    }

    /// <summary>The joining word in front of <paramref name="next"/>; an empty one at the start when a comma joins the foods.</summary>
    private static (int At, int Length) JoinerBefore(string text, string next, int from)
    {
        var joiner = Joiner().Match(text, from);
        var nextAt = IndexOfWord(text, next, from);
        return joiner.Success && (nextAt < 0 || joiner.Index < nextAt) ? (joiner.Index, joiner.Length) : (from, 0);
    }

    /// <summary>Same length, so that positions fit both: a word of the name never comes from a bracket.</summary>
    private static string WithoutBrackets(string rawText) => Brackets().Replace(rawText, m => new string(' ', m.Length));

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

    [GeneratedRegex(@"(?<!\p{L})(?:und|plus|sowie|u)(?!\p{L})|[+&]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Joiner();

    [GeneratedRegex(@"\S+")]
    private static partial Regex Words();
}
