using System.Text.RegularExpressions;

namespace DAOlicious.Web.Shopping.Receipts;

/// <summary>
/// Finds the receipt line for each shopping-list item ("Milch" → "M-Budget Vollmilch UHT 1l"):
/// every word of the item must be a word of the receipt line, or the start or end of one
/// (German compounds: "Voll|milch", "Rahm|quark"). Whole words and compound heads win over
/// compound starts, the item with the fewest possible lines picks first, and each receipt
/// line serves one item. A first, plain heuristic; aliases the household
/// teaches come with wish 11b (ADR 0030). Pure, no I/O.
/// </summary>
public static partial class ReceiptMatch
{
    /// <summary>
    /// The matching receipt line per list item name (only items that found one) and the receipt
    /// lines no item took, in receipt order.
    /// </summary>
    public static (IReadOnlyDictionary<string, ReceiptLine> ByItem, IReadOnlyList<ReceiptLine> Unmatched) Match(
        IEnumerable<string> items, IReadOnlyList<ReceiptLine> lines)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(lines);
        var names = items.Where(n => Words(n).Count > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var lineWords = lines.Select(l => Words(l.Name)).ToList();
        var used = new bool[lines.Count];
        var result = new Dictionary<string, ReceiptLine>(StringComparer.OrdinalIgnoreCase);
        foreach (var head in (bool[])[true, false])
        {
            // Most constrained item first, so "Vollmilch" keeps its only line and "Milch" takes another.
            var candidates = names.Where(n => !result.ContainsKey(n))
                .Select(n => (Name: n, Lines: Enumerable.Range(0, lines.Count)
                    .Where(i => Words(n).All(w => lineWords[i].Any(lw => Fits(w, lw, head)))).ToList()))
                .Where(c => c.Lines.Count > 0)
                .OrderBy(c => c.Lines.Count);
            foreach (var (name, matching) in candidates)
            {
                var index = matching.FirstOrDefault(i => !used[i], -1);
                if (index >= 0)
                {
                    used[index] = true;
                    result[name] = lines[index];
                }
            }
        }

        return (result, [.. lines.Where((_, i) => !used[i])]);
    }

    /// <summary>
    /// German compounds put the head last: "Voll|milch" is milk, "Rahm|quark" is quark. So the
    /// item word as the whole word or its end matches first, as its start only in the second pass.
    /// </summary>
    private static bool Fits(string wanted, string word, bool head) =>
        word == wanted || word.EndsWith(wanted, StringComparison.Ordinal) || (!head && word.StartsWith(wanted, StringComparison.Ordinal));

    /// <summary>
    /// Upper-case words of at least three letters with umlauts folded both ways, so "Rüebli",
    /// "RUEBLI" and "Ruebli" are the same word (applied to both sides, so only equality matters).
    /// </summary>
    internal static List<string> Words(string? text) =>
        [.. NonLetters().Split(Fold(text ?? "")).Where(w => w.Length >= 3)];

    private static string Fold(string text) =>
        text.ToUpperInvariant()
            .Replace("\u00C4", "A", StringComparison.Ordinal)
            .Replace("\u00D6", "O", StringComparison.Ordinal)
            .Replace("\u00DC", "U", StringComparison.Ordinal)
            .Replace("AE", "A", StringComparison.Ordinal)
            .Replace("OE", "O", StringComparison.Ordinal)
            .Replace("UE", "U", StringComparison.Ordinal)
            .Replace("\u00DF", "SS", StringComparison.Ordinal)
            .Replace("É", "E", StringComparison.Ordinal)
            .Replace("È", "E", StringComparison.Ordinal)
            .Replace("À", "A", StringComparison.Ordinal);

    [GeneratedRegex(@"[^A-Z]+")]
    private static partial Regex NonLetters();
}
