using System.Globalization;
using System.Text;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Finding the keys in a text and folding both to the same spelling.</summary>
public sealed partial class TraitMatcher
{
    /// <summary>The matches of a text as written, for texts that need nothing but its entries.</summary>
    private List<(TraitEntry Entry, int End)> FindInText(string written) =>
        FindLongestMatches(Fold(written), Fold(JoinHyphens(written)), written: written);

    private List<(TraitEntry Entry, int End)> FindLongestMatches(
        string text, string? joined = null, List<(string Name, int Start)>? heads = null, string? written = null, LineShape? shape = null)
    {
        var gaps = NameGaps.Of(written ?? text, shape);

        var candidates = new List<(int Start, int End, int Rank, TraitEntry Entry)>();
        var writtenKeys = _keys.In(text);
        foreach (var entry in writtenKeys.Where(e => e.After is null))
        {
            foreach (var start in Occurrences(text, entry.Key, entry.Mode)
                .Where(s => !IsRuledOut(entry, text, joined, s, gaps) && StandsTogether(entry, s, gaps.Loose)))
            {
                candidates.Add((ClaimStart(entry, text, joined, start, gaps), start + entry.Key.Length, RankOf(entry), entry));
            }
        }

        foreach (var (name, start) in heads ?? [])
        {
            candidates.AddRange(_nameEntries.Where(e => e.Key == name)
                .Select(e => (start, start + e.Key.Length, e.Key.Length * 2, e)));
        }

        candidates.AddRange(BridgedCandidates(text, joined));
        candidates.AddRange(SplitBakeCandidates(writtenKeys, text, joined ?? text, shape ?? new LineShape(0, 0, [text]), candidates));
        candidates.AddRange([.. FillingCandidates(text, joined ?? text, candidates)]);
        var accepted = new List<(int Start, int End)>();
        var result = new List<(TraitEntry Entry, int End)>();
        foreach (var (start, end, _, entry) in candidates.OrderByDescending(c => c.Rank).ThenBy(c => c.Start).ThenBy(c => c.Entry.After is null))
        {
            if (accepted.Any(a => start < a.End && a.Start < end))
            {
                continue;
            }

            accepted.Add((start, end));
            result.Add(WithoutMeatOfSpiceMix((entry, end), text, joined));
        }

        return WithoutSwapsInSweets(WithPossibleDishes(result, text, joined, gaps), text);
    }

    /// <summary>True when a match ending at <paramref name="end"/> is the head of its word.</summary>
    private static bool IsHead(string text, int end)
    {
        var wordEnd = text.IndexOf(' ', end, StringComparison.Ordinal);
        var tail = text[end..(wordEnd < 0 ? text.Length : wordEnd)];
        return HeadTails.Contains(tail, StringComparer.Ordinal);
    }

    /// <summary>Start positions where <paramref name="key"/> occurs in the folded text in the given mode.</summary>
    private static IEnumerable<int> Occurrences(string text, string key, TraitMatchMode mode)
    {
        var index = text.IndexOf(key, StringComparison.Ordinal);
        while (index >= 0)
        {
            var end = index + key.Length;
            var atWordStart = index == 0 || text[index - 1] == ' ';
            var atWordEnd = end == text.Length || text[end] == ' ';
            var fits = mode switch
            {
                TraitMatchMode.Word => atWordStart && atWordEnd,
                TraitMatchMode.Prefix => atWordStart,
                TraitMatchMode.Suffix => atWordEnd && !atWordStart,
                TraitMatchMode.Part => true,
                TraitMatchMode.Cuts => atWordStart && OnlyCutsRegex().IsMatch(text, end),
                TraitMatchMode.BeforeCut => atWordStart && BeforeCutRegex().IsMatch(text, end),
                TraitMatchMode.Name => false,
                _ => false,
            };
            if (fits)
            {
                yield return index;
            }

            index = text.IndexOf(key, index + 1, StringComparison.Ordinal);
        }
    }

    /// <summary>
    /// Cuts the text at the first word that introduces an alternative and drops parentheses
    /// containing one ("Butter (oder vegane Margarine)"). Plain qualifiers like "(vegan)" stay.
    /// </summary>
    private static string WithoutAlternatives(string rawText)
    {
        var builder = new StringBuilder();
        var depth = 0;
        var group = new StringBuilder();
        foreach (var c in rawText)
        {
            if (c == '(')
            {
                depth++;
                continue;
            }

            if (c == ')' && depth > 0)
            {
                depth--;
                if (depth == 0)
                {
                    var inner = group.ToString();
                    if (!HasAlternativeMarker(Fold(inner)))
                    {
                        _ = builder.Append(' ').Append(inner).Append(' ');
                    }

                    _ = group.Clear();
                }

                continue;
            }

            _ = depth > 0 ? group.Append(c) : builder.Append(c);
        }

        var main = Fold(builder.ToString());
        var cut = AlternativeMarkers
            .Select(m => FirstWordIndex(main, m))
            .Where(i => i >= 0)
            .DefaultIfEmpty(main.Length)
            .Min();
        return main[..cut];
    }

    private static bool HasAlternativeMarker(string folded) =>
        AlternativeMarkers.Any(m => FirstWordIndex(folded, m) >= 0);

    private static int FirstWordIndex(string text, string word)
    {
        var padded = $" {text} ";
        var index = padded.IndexOf($" {word} ", StringComparison.Ordinal);
        return index < 0 ? -1 : index;
    }

    // ------------------------------------------------------------------
    // Text folding: lower case, umlauts to ae/oe/ue, accents removed,
    // every non-letter becomes a single space.
    // ------------------------------------------------------------------

#pragma warning disable CA1308 // lower case is intentional (matching key)
    /// <summary>Folds text for matching (public for tests and the knowledge-base tooling).</summary>
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var lower = text.ToLowerInvariant()
            .Replace("ä", "ae", StringComparison.Ordinal)
            .Replace("ö", "oe", StringComparison.Ordinal)
            .Replace("ü", "ue", StringComparison.Ordinal)
            .Replace("ß", "ss", StringComparison.Ordinal);

        var builder = new StringBuilder(lower.Length);
        var lastWasSpace = true;
        foreach (var c in lower.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            if (c is >= 'a' and <= 'z')
            {
                _ = builder.Append(c);
                lastWasSpace = false;
            }
            else if (!lastWasSpace)
            {
                _ = builder.Append(' ');
                lastWasSpace = true;
            }
        }

        return builder.ToString().TrimEnd();
    }
#pragma warning restore CA1308
}
