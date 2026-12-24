using System.Globalization;
using System.Text;

namespace DAOlicious.Data;

/// <summary>
/// Tolerant recipe search over the stored title and ingredient names (ADR 0012).
/// Pure and deterministic: no index, no network, a plain comparison per recipe.
/// Every word of the query must match a word of the recipe: exactly, as the start or
/// part of a word ("tomate" finds "Kirschtomaten") or with a small typo ("tomtae").
/// Accents, umlauts and their spellings ("ä", "ae", "a") count as the same letter.
/// </summary>
public sealed class RecipeSearch
{
    /// <summary>Query words shorter than this only match as a word start (no typo tolerance).</summary>
    private const int MinFuzzyLength = 4;

    private readonly string[] _words;

    private RecipeSearch(string[] words)
    {
        _words = words;
    }

    /// <summary>The normalized query words; empty when the query has none.</summary>
    public IReadOnlyList<string> Words => _words;

    /// <summary>true when the query has at least one word.</summary>
    public bool IsEmpty => _words.Length == 0;

    /// <summary>Parses a query as the person typed it.</summary>
    public static RecipeSearch Parse(string? query) => new([.. Tokenize(query).Distinct(StringComparer.Ordinal)]);

    /// <summary>
    /// How well a recipe matches: 0 = not at all, higher = better. Title hits beat
    /// ingredient hits, exact words beat word starts, word parts and typos.
    /// </summary>
    public int Score(string title, IEnumerable<string>? terms)
    {
        if (IsEmpty)
        {
            return 1;
        }

        var titleWords = Tokenize(title).ToArray();
        var termWords = (terms ?? []).SelectMany(Tokenize).Distinct(StringComparer.Ordinal).ToArray();
        var total = 0;
        foreach (var word in _words)
        {
            var best = Math.Max(BestMatch(word, titleWords) * 2, BestMatch(word, termWords));
            if (best == 0)
            {
                return 0;
            }

            total += best;
        }

        return total;
    }

    /// <summary>
    /// Lower case without accents; umlauts and ß folded the way people type them
    /// without a German keyboard ("Käse", "Kaese" and "Kase" are the same word).
    /// </summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

#pragma warning disable CA1308 // search compares folded lower-case text, never shown
        var lower = text.ToLowerInvariant()
            .Replace("ß", "ss", StringComparison.Ordinal)
            .Replace("ae", "a", StringComparison.Ordinal)
            .Replace("oe", "o", StringComparison.Ordinal)
            .Replace("ue", "u", StringComparison.Ordinal);
#pragma warning restore CA1308
        var builder = new StringBuilder(lower.Length);
        foreach (var c in lower.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
            {
                _ = builder.Append(char.IsLetterOrDigit(c) ? c : ' ');
            }
        }

        return builder.ToString();
    }

    internal static IEnumerable<string> Tokenize(string? text) =>
        Normalize(text).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    /// <summary>4 exact word, 3 word start, 2 part of a word, 1 typo, 0 no match.</summary>
    private static int BestMatch(string word, string[] candidates)
    {
        var best = 0;
        foreach (var candidate in candidates)
        {
            var score = Match(word, candidate);
            if (score > best)
            {
                best = score;
                if (best == 4)
                {
                    break;
                }
            }
        }

        return best;
    }

    private static int Match(string word, string candidate)
    {
        if (candidate == word)
        {
            return 4;
        }

        if (candidate.StartsWith(word, StringComparison.Ordinal))
        {
            return 3;
        }

        if (word.Length < MinFuzzyLength)
        {
            return 0;
        }

        if (candidate.Contains(word, StringComparison.Ordinal))
        {
            return 2;
        }

        // Typo while typing: compare with the candidate's start of about the same length,
        // so "tomtae" finds "Tomatensauce" and "zuchini" finds "Zucchini".
        var allowed = word.Length >= 8 ? 2 : 1;
        for (var length = word.Length - allowed; length <= word.Length + allowed; length++)
        {
            if (length >= MinFuzzyLength - 1 && length <= candidate.Length
                && Distance(word, candidate.AsSpan(0, length), allowed) <= allowed)
            {
                return 1;
            }
        }

        return 0;
    }

    /// <summary>Optimal string alignment distance (Damerau-Levenshtein with adjacent swaps), capped at <paramref name="max"/> + 1.</summary>
    private static int Distance(string a, ReadOnlySpan<char> b, int max)
    {
        if (Math.Abs(a.Length - b.Length) > max)
        {
            return max + 1;
        }

        var previous2 = new int[b.Length + 1];
        var previous = new int[b.Length + 1];
        var current = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++)
        {
            previous[j] = j;
        }

        for (var i = 1; i <= a.Length; i++)
        {
            current[0] = i;
            var rowMin = current[0];
            for (var j = 1; j <= b.Length; j++)
            {
                var cost = a[i - 1] == b[j - 1] ? 0 : 1;
                var value = Math.Min(Math.Min(previous[j] + 1, current[j - 1] + 1), previous[j - 1] + cost);
                if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                {
                    value = Math.Min(value, previous2[j - 2] + 1);
                }

                current[j] = value;
                rowMin = Math.Min(rowMin, value);
            }

            if (rowMin > max)
            {
                return max + 1;
            }

            (previous2, previous, current) = (previous, current, previous2);
        }

        return previous[b.Length];
    }
}
