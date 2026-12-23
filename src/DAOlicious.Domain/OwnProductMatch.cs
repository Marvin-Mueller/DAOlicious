namespace DAOlicious.Domain;

/// <summary>
/// Which of the household's kept products are the same kind of thing as a scanned product that does
/// not suit (ADR 0032): "Laktosefreie Milch" for a scanned "Vollmilch". Stricter than
/// <see cref="ScannedProductLines"/>, because the answer names the kept product instead: the item's
/// main word must be what the scanned product is ("Milch" is not in "Milchschokolade" or in
/// "Keks mit Milch"), while the claims it is bought for ("laktosefrei", "vegan") need not be on
/// the scanned one. Pure.
/// </summary>
public static class OwnProductMatch
{
    /// <summary>Shortest main word found at the end of a compound; "Eis" would be in "Reis".</summary>
    private const int MinCompoundEnd = 4;

    /// <summary>What follows one of these says what is in or on the product, not what it is.</summary>
    private static readonly HashSet<string> Connectors =
        new(["MIT", "OHNE", "IN", "IM", "AUS", "AN", "AUF", "F\u00DCR", "ZUM", "ZUR", "VON"], StringComparer.Ordinal);

    private static readonly string[] ClaimStems = ["VEGAN", "VEGETARISCH", "PFLANZLICH"];

    private static readonly string[] FreeEndings = ["FREI", "FREIE", "FREIER", "FREIES", "FREIEN", "FREIEM"];

    /// <summary>The kept items of that kind, the most specific first; never the scanned product itself.</summary>
    /// <param name="productName">Name of the scanned product.</param>
    /// <param name="barcode">Its normalised barcode.</param>
    /// <param name="kept">The household's items with the barcode of their kept product.</param>
    public static IReadOnlyList<ScanListLine> Find(string? productName, string? barcode, IEnumerable<ScanListLine> kept)
    {
        ArgumentNullException.ThrowIfNull(kept);
        var product = MainPart(ScannedProductLines.Words(productName));
        return [.. kept
            .Where(item => !string.IsNullOrEmpty(item.Barcode)
                && !string.Equals(item.Barcode, barcode, StringComparison.Ordinal)
                && IsSameKind(item.Name, product))
            .OrderByDescending(item => item.Name.Length)
            .ThenBy(item => item.Key, StringComparer.Ordinal)];
    }

    private static bool IsSameKind(string item, List<string> product)
    {
        var words = MainPart(ScannedProductLines.Words(item))
            .Where(w => w.Length >= ScannedProductLines.MinWordLength && !IsClaim(w))
            .ToList();
        return words.Count > 0
            && words.TrueForAll(w => product.Exists(p => p == w || (w.Length >= MinCompoundEnd && p.EndsWith(w, StringComparison.Ordinal))));
    }

    /// <summary>The words before the first connector; all of them when the name starts with one.</summary>
    private static List<string> MainPart(List<string> words)
    {
        var end = words.FindIndex(Connectors.Contains);
        return end > 0 ? words[..end] : words;
    }

    private static bool IsClaim(string word) =>
        Array.Exists(ClaimStems, s => word.StartsWith(s, StringComparison.Ordinal))
        || Array.Exists(FreeEndings, s => word.EndsWith(s, StringComparison.Ordinal));
}
