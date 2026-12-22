using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Grain compounds with word parts in between (rye-compound-wheat). "Roggenbrot" is its own
/// entry (rye, may hold wheat), but "Roggenvollkornbrot" or "Roggen-Vollkornmehl" would only
/// find the generic "brot" or "mehl", which mean wheat. An entry marked <c>bridges</c> whose key
/// is a grain plus its head (<c>roggen</c> + <c>brot</c>) therefore also takes the place of the head
/// when the grain stands earlier in the same word or is joined to it by a hyphen
/// ("Roggen-Vollkornbrot"; a comma or space, as in "Roggen, Mehl", is no compound). It ranks just
/// above the plain head and below every longer entry, so "Roggenmischbrot" stays the wheat of
/// "mischbrot", and the word parts in between ("vollkorn") keep their own traits.
/// </summary>
public sealed partial class TraitMatcher
{
    private IEnumerable<(int Start, int End, int Rank, TraitEntry Entry)> BridgedCandidates(string text, string? joined)
    {
        foreach (var entry in Entries.Where(e => e.Bridges))
        {
            var head = entry.AlternativesOf!;
            var grain = entry.Key[..^head.Length];
            foreach (var start in Occurrences(text, head, TraitMatchMode.Part))
            {
                if (GrainBefore(text, joined, grain, start, head.Length))
                {
                    yield return (start, start + head.Length, (head.Length * 2) + 1, entry);
                }
            }
        }
    }

    /// <summary>
    /// Word parts that may stand between grain and head. An allowlist, not a denylist: any other
    /// part ("misch", "emmer", "spelz", "weiss") may name wheat, so the generic head keeps it.
    /// </summary>
    private static readonly string[] BridgeParts = ["vollkorn", "sauerteig", "schrot", "fein", "grob"];

    /// <summary>
    /// True when <paramref name="grain"/> stands before the head at <paramref name="headStart"/>
    /// with only <see cref="BridgeParts"/> in between: in the same word ("roggen|vollkorn|brot"),
    /// or ending the word right before it when the line wrote both as one hyphenated compound
    /// ("Roggen-Vollkornbrot", "Roggen-Mehl"). Folding turns the hyphen into a space, so
    /// <paramref name="joined"/>, the line folded with its hyphens dropped, tells a compound from
    /// a list ("Roggen, Mehl"). Without it only the same word counts.
    /// </summary>
    private static bool GrainBefore(string text, string? joined, string grain, int headStart, int headLength)
    {
        var wordStart = text.AsSpan(0, headStart).LastIndexOf(' ') + 1;
        var inWord = text.AsSpan(wordStart, headStart - wordStart).LastIndexOf(grain, StringComparison.Ordinal);
        if (inWord >= 0)
        {
            var middle = text.AsSpan(wordStart + inWord + grain.Length, headStart - wordStart - inWord - grain.Length);
            return !middle.IsEmpty && OnlyBridgeParts(middle);
        }

        return joined is not null
            && wordStart > 0
            && text[..(wordStart - 1)].EndsWith(grain, StringComparison.Ordinal)
            && OnlyBridgeParts(text.AsSpan(wordStart, headStart - wordStart))
            && joined.Contains(grain + text[wordStart..(headStart + headLength)], StringComparison.Ordinal);
    }

    private static bool OnlyBridgeParts(ReadOnlySpan<char> middle)
    {
        var rest = middle.ToString();
        while (rest.Length > 0)
        {
            var part = Array.Find(BridgeParts, p => rest.StartsWith(p, StringComparison.Ordinal));
            if (part is null)
            {
                return false;
            }

            rest = rest[part.Length..];
        }

        return true;
    }

    /// <summary>
    /// Scraped lines carry typographic dashes ("Nuss–Ecken") and soft hyphens; each reads like the
    /// hyphen it stands for, so the word counts both split and joined.
    /// </summary>
    internal static string WithPlainHyphens(string text) => AnyDashRegex().Replace(text, "-");

    [GeneratedRegex(@"[\p{Pd}\u2212\u00AD]", RegexOptions.CultureInvariant)]
    private static partial Regex AnyDashRegex();

    /// <summary>Drops a hyphen between two letters ("Roggen-Vollkornbrot" → "RoggenVollkornbrot").</summary>
    private static string JoinHyphens(string text)
    {
        var builder = new System.Text.StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '-' && i > 0 && i + 1 < text.Length && char.IsLetter(text[i - 1]) && char.IsLetter(text[i + 1]))
            {
                continue;
            }

            _ = builder.Append(text[i]);
        }

        return builder.ToString();
    }
}
