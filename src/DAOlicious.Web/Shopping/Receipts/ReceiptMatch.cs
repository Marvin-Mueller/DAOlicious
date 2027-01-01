using System.Text.RegularExpressions;

namespace DAOlicious.Web.Shopping.Receipts;

/// <summary>
/// Finds the receipt line for each shopping-list item ("Milch" → "M-Budget Vollmilch UHT 1l"):
/// every word of the item must be a word of the receipt line, or the start or end of one
/// (German compounds: "Voll|milch", "Rahm|quark"). Whole words and compound heads win over
/// compound starts, the item with the fewest possible lines picks first, and each receipt
/// line serves one item. Before that, lines the household assigned by hand once
/// (<see cref="ReceiptAliasStore"/>) go straight to their item; common receipt
/// abbreviations ("LF", "Vollm.") are spelled out and adjective endings ignored
/// ("laktosefreie" = "laktosefrei"). Pure, no I/O.
/// </summary>
public static partial class ReceiptMatch
{
    /// <summary>
    /// The matching receipt line per list item name (only items that found one) and the receipt
    /// lines no item took, in receipt order.
    /// </summary>
    /// <param name="items">Names of the list items.</param>
    /// <param name="lines">Receipt lines in receipt order.</param>
    /// <param name="aliases">Item name per <see cref="AliasKey"/> the household taught; null for none.</param>
    public static (IReadOnlyDictionary<string, ReceiptLine> ByItem, IReadOnlyList<ReceiptLine> Unmatched) Match(
        IEnumerable<string> items, IReadOnlyList<ReceiptLine> lines, IReadOnlyDictionary<string, string>? aliases = null)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(lines);
        var names = items.Where(n => Words(n).Count > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var lineWords = lines.Select(l => Words(l.Name)).ToList();
        var used = new bool[lines.Count];
        var result = new Dictionary<string, ReceiptLine>(StringComparer.OrdinalIgnoreCase);
        // Taught lines first: the household said so, no heuristic may take them.
        for (var i = 0; i < lines.Count && aliases is { Count: > 0 }; i++)
        {
            if (aliases.TryGetValue(AliasKey(lines[i].Name), out var item)
                && names.FirstOrDefault(n => string.Equals(n.Trim(), item, StringComparison.OrdinalIgnoreCase)) is { } name
                && !result.ContainsKey(name))
            {
                used[i] = true;
                result[name] = lines[i];
            }
        }

        foreach (var head in (bool[])[true, false])
        {
            // Most constrained item first, so "Vollmilch" keeps its only line and "Milch" takes another.
            // With equally many, the one that names more of the line: the only "Hafermilch" is no "Milch".
            var candidates = names.Where(n => !result.ContainsKey(n))
                .Select(n => (Name: n, Lines: Enumerable.Range(0, lines.Count)
                    .Where(i => Words(n).All(w => lineWords[i].Any(lw => Fits(w, lw, head)))).ToList()))
                .Where(c => c.Lines.Count > 0)
                .OrderBy(c => c.Lines.Count)
                .ThenByDescending(c => Words(c.Name).Sum(w => w.Length));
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
    /// The key a receipt line is remembered under: its words as <see cref="Words"/> reads them,
    /// so sizes, prices and spacing do not matter ("Vollmilch UHT 1l" and "VOLLMILCH UHT 0.5L"
    /// share one key). Empty when the line has no word.
    /// </summary>
    public static string AliasKey(string? text) => string.Join(' ', Words(text));

    /// <summary>
    /// Upper-case words of at least three letters with umlauts folded both ways, so "Rüebli",
    /// "RUEBLI" and "Ruebli" are the same word (applied to both sides, so only equality matters);
    /// receipt abbreviations spelled out, adjective endings dropped from long words.
    /// </summary>
    internal static List<string> Words(string? text) =>
        [.. NonLetters().Split(Fold(text ?? ""))
            .Select(w => Abbreviations.GetValueOrDefault(w, w))
            .Where(w => w.Length >= 3)
            .Select(Stem)];

    /// <summary>
    /// Abbreviations that Swiss and German receipts print for common items (folded spelling).
    /// Only unambiguous ones: a wrong expansion would match the wrong item.
    /// </summary>
    private static readonly Dictionary<string, string> Abbreviations = new(StringComparer.Ordinal)
    {
        ["LF"] = "LAKTOSEFREI",
        ["LAKTOSEFR"] = "LAKTOSEFREI",
        ["VOLLM"] = "VOLLMILCH",
        ["MAGERM"] = "MAGERMILCH",
        ["JOGH"] = "JOGHURT",
        ["JOG"] = "JOGHURT",
        ["KART"] = "KARTOFFELN",
        ["KAROTT"] = "KAROTTEN",
        ["ZWIEB"] = "ZWIEBELN",
    };

    /// <summary>
    /// Drops a German adjective or plural ending from words of six letters or more, so
    /// "LAKTOSEFREIE" and "LAKTOSEFREI", "ZWIEBELN" and "ZWIEBEL" are one word.
    /// </summary>
    private static string Stem(string word)
    {
        if (word.Length < 6)
        {
            return word;
        }

        foreach (var ending in (string[])["EN", "ER", "ES", "EM", "N", "E"])
        {
            if (word.EndsWith(ending, StringComparison.Ordinal) && word.Length - ending.Length >= 5)
            {
                return word[..^ending.Length];
            }
        }

        return word;
    }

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
