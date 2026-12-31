namespace DAOlicious.Domain;

/// <summary>An open shopping-list line as the scan answer sees it.</summary>
/// <param name="Key">Merge key of the line.</param>
/// <param name="Name">The line as shown ("Milch").</param>
/// <param name="Barcode">Barcode of the household's product for this item, if one was kept from a scan.</param>
/// <param name="Learned">That product was learned from what was bought, nobody chose it.</param>
public sealed record ScanListLine(string Key, string Name, string? Barcode = null, bool Learned = false);

/// <summary>
/// Which open shopping-list lines a scanned product probably is (ADR 0032): first the
/// lines whose kept product has this very barcode, then lines whose every word starts or ends a word of
/// the product's name ("Milch" in "Valflora Vollmilch UHT", "Rahm" in "Vollrahm"). Only a
/// suggestion: the person ticks the line off by tapping, nothing happens on its own. Pure.
/// </summary>
public static class ScannedProductLines
{
    /// <summary>Most lines suggested for one product.</summary>
    public const int MaxSuggestions = 3;

    /// <summary>Shortest word of a line name that has to appear; shorter ones ("1", "à") are ignored.</summary>
    public const int MinWordLength = 3;

    /// <summary>The suggested lines, best first, at most <see cref="MaxSuggestions"/>.</summary>
    /// <param name="productName">Name of the scanned product (may include the brand).</param>
    /// <param name="barcode">Its normalised barcode.</param>
    /// <param name="openLines">Open lines of the list.</param>
    public static IReadOnlyList<ScanListLine> Suggest(string? productName, string? barcode, IEnumerable<ScanListLine> openLines)
    {
        ArgumentNullException.ThrowIfNull(openLines);
        var words = Words(productName);
        return [.. openLines
            .Select(line => (Line: line, Rank: Rank(line, barcode, words)))
            .Where(x => x.Rank > 0)
            .OrderByDescending(x => x.Rank)
            .Select(x => x.Line)
            .Take(MaxSuggestions)];
    }

    /// <summary>2 = same barcode as the kept product, 1 = name match, 0 = no match. A longer line name ranks higher among name matches.</summary>
    private static double Rank(ScanListLine line, string? barcode, IReadOnlyList<string> productWords)
    {
        if (!string.IsNullOrEmpty(barcode) && string.Equals(line.Barcode, barcode, StringComparison.Ordinal))
        {
            return 2;
        }

        var lineWords = Words(line.Name).Where(w => w.Length >= MinWordLength).ToList();
        var matches = lineWords.Count > 0
            && lineWords.All(w => productWords.Any(p => PartOfCompound(p, w)));
        return matches ? 1 + (Math.Min(line.Name.Length, 80) / 1000.0) : 0;
    }

    /// <summary>
    /// Whether <paramref name="word"/> is the product word or its start or end, as parts of a
    /// German compound are ("MILCH" in "VOLLMILCH", "KARTOFFEL" in "KARTOFFELSTOCK"), not
    /// anywhere inside it ("EIS" is not in "WEISSBROT", "REIS" not in "PREISELBEEREN").
    /// </summary>
    private static bool PartOfCompound(string productWord, string word) =>
        productWord.StartsWith(word, StringComparison.Ordinal) || productWord.EndsWith(word, StringComparison.Ordinal);

    /// <summary>Upper-case words of letters and digits; "ß" counts as "ss" so Swiss and German spellings meet.</summary>
    internal static List<string> Words(string? text)
    {
        var upper = (text ?? "").Replace("ß", "ss", StringComparison.Ordinal).ToUpperInvariant();
        var separators = upper.Where(c => !char.IsLetterOrDigit(c)).Distinct().ToArray();
        return [.. upper.Split(separators, StringSplitOptions.RemoveEmptyEntries)];
    }
}
