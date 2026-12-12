namespace DAOlicious.Knowledge;

/// <summary>
/// Grain compounds with word parts in between (rye-compound-wheat). "Roggenbrot" is its own
/// entry (rye, may hold wheat), but "Roggenvollkornbrot" or "Roggen-Vollkornmehl" would only
/// find the generic "brot" or "mehl", which mean wheat. An entry marked <c>bridges</c> whose key
/// is a grain plus its head (<c>roggen</c> + <c>brot</c>) therefore also takes the place of the head
/// when the grain stands earlier in the same word or ends the word right before it. It ranks just
/// above the plain head and below every longer entry, so "Roggenmischbrot" stays the wheat of
/// "mischbrot", and the word parts in between ("vollkorn") keep their own traits.
/// </summary>
public sealed partial class TraitMatcher
{
    private IEnumerable<(int Start, int End, int Rank, TraitEntry Entry)> BridgedCandidates(string text)
    {
        foreach (var entry in Entries.Where(e => e.Bridges))
        {
            var head = entry.AlternativesOf!;
            var grain = entry.Key[..^head.Length];
            foreach (var start in Occurrences(text, head, TraitMatchMode.Part))
            {
                if (GrainBefore(text, grain, start))
                {
                    yield return (start, start + head.Length, (head.Length * 2) + 1, entry);
                }
            }
        }
    }

    /// <summary>
    /// True when <paramref name="grain"/> stands before the head at <paramref name="headStart"/>,
    /// with something in between: in the same word ("roggen|vollkorn|brot") or at the end of the
    /// word right before it ("roggen vollkornbrot", from "Roggen-Vollkornbrot").
    /// </summary>
    private static bool GrainBefore(string text, string grain, int headStart)
    {
        var wordStart = text.AsSpan(0, headStart).LastIndexOf(' ') + 1;
        var inWord = text.IndexOf(grain, wordStart, headStart - wordStart, StringComparison.Ordinal);
        return (inWord >= 0 && inWord + grain.Length < headStart)
            || (wordStart > 0 && text[..(wordStart - 1)].EndsWith(grain, StringComparison.Ordinal));
    }
}
