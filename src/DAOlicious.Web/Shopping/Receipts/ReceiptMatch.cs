using System.Text.RegularExpressions;

namespace DAOlicious.Web.Shopping.Receipts;

/// <summary>
/// Finds the receipt line for each shopping-list item ("Milch" → "M-Budget Vollmilch UHT 1l"):
/// every word of the item must be a word of the receipt line, or the start or end of one
/// (German compounds: "Voll|milch", "Rahm|quark"). Exact words win over compound parts, and
/// each receipt line serves one item. A first, plain heuristic; aliases the household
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
        foreach (var exact in (bool[])[true, false])
        {
            foreach (var name in names.Where(n => !result.ContainsKey(n)))
            {
                var wanted = Words(name);
                var index = Enumerable.Range(0, lines.Count)
                    .FirstOrDefault(i => !used[i] && wanted.All(w => lineWords[i].Any(lw => Fits(w, lw, exact))), -1);
                if (index >= 0)
                {
                    used[index] = true;
                    result[name] = lines[index];
                }
            }
        }

        return (result, [.. lines.Where((_, i) => !used[i])]);
    }

    private static bool Fits(string wanted, string word, bool exact) =>
        exact ? word == wanted : word.StartsWith(wanted, StringComparison.Ordinal) || word.EndsWith(wanted, StringComparison.Ordinal);

    /// <summary>
    /// Upper-case words of at least three letters with umlauts folded both ways, so "Rüebli",
    /// "RUEBLI" and "Ruebli" are the same word (applied to both sides, so only equality matters).
    /// </summary>
    internal static List<string> Words(string? text) =>
        [.. NonLetters().Split(Fold(text ?? "")).Where(w => w.Length >= 3)];

    private static string Fold(string text) =>
        text.ToUpperInvariant()
            .Replace("Ä", "A", StringComparison.Ordinal)
            .Replace("Ö", "O", StringComparison.Ordinal)
            .Replace("Ü", "U", StringComparison.Ordinal)
            .Replace("AE", "A", StringComparison.Ordinal)
            .Replace("OE", "O", StringComparison.Ordinal)
            .Replace("UE", "U", StringComparison.Ordinal)
            .Replace("ß", "SS", StringComparison.Ordinal)
            .Replace("É", "E", StringComparison.Ordinal)
            .Replace("È", "E", StringComparison.Ordinal)
            .Replace("À", "A", StringComparison.Ordinal);

    [GeneratedRegex(@"[^A-Z]+")]
    private static partial Regex NonLetters();
}
