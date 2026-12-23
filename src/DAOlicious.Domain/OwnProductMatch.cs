namespace DAOlicious.Domain;

/// <summary>
/// Which of the household's kept products are the same kind of thing as a scanned product that does
/// not suit (ADR 0032): "Laktosefreie Milch" for a scanned "Vollmilch". Stricter than
/// <see cref="ScannedProductLines"/>, because the answer names the kept product instead: the item's
/// main word must be what the scanned product is ("Milch" is not in "Milchschokolade" or in
/// "Keks mit Milch"), while the claims it is bought for ("laktosefrei", "vegan", "bio") need not be
/// on the scanned one. A word after it that is not known to only describe it speaks against a match
/// ("Butter Croissant"): naming nothing is better than naming the wrong thing. Pure.
/// </summary>
public static class OwnProductMatch
{
    /// <summary>Shortest main word found at the end of a compound; "Eis" would be in "Reis".</summary>
    private const int MinCompoundEnd = 4;

    /// <summary>What follows one of these says what is in or on the product, not what it is.</summary>
    private static readonly HashSet<string> Connectors =
        new(["MIT", "OHNE", "IN", "IM", "AUS", "AN", "AUF", "F\u00DCR", "ZUM", "ZUR", "VON"], StringComparer.Ordinal);

    private static readonly string[] ClaimStems = ["VEGAN", "VEGETARISCH", "PFLANZLICH", "BIOLOGISCH"];

    /// <summary>Words behind the main word that describe it; any other could be the food it is only an ingredient of.</summary>
    private static readonly HashSet<string> Descriptions = new(
        ["UHT", "ESL", "PAST", "LIGHT", "NATURE", "CLASSIC", "ORIGINAL", "EXTRA", "SCHEIBEN", "VANILLE", "ERDBEERE"],
        StringComparer.Ordinal);

    /// <summary>
    /// Describing words that also come inflected ("gehackte"). Kept apart from <see cref="Descriptions"/>,
    /// because an ending turns some of those into a food: "past" into "Paste".
    /// </summary>
    private static readonly HashSet<string> DescribingAdjectives = new(
        [
            "PASTEURISIERT", "HOMOGENISIERT", "HALTBAR", "FRISCH", "FETTARM", "ENTRAHMT", "NATUR", "KLASSISCH", "MILD", "FEIN",
            "UNGESALZEN", "GESALZEN", "GERIEBEN", "GEHACKT", "PASSIERT", "GEMAHLEN", "GESCHNITTEN", "STREICHZART",
        ],
        StringComparer.Ordinal);

    private static readonly string[] Inflections = ["", "E", "ER", "ES", "EN", "EM"];

    /// <summary>Foods that name their flavour behind them: "Butterkeks Vollmilch" is no milk.</summary>
    private static readonly string[] FlavouredKinds =
        [
            "KEKS", "KEKSE", "SCHOKOLADE", "SCHOGGI", "RIEGEL", "WAFFEL", "WAFFELN", "PRALINEN", "PUDDING", "GLACE", "CHIPS", "PIZZA",
            "TOAST", "JOGHURT",
        ];

    private const string Vowels = "AEIOUY\u00C4\u00D6\u00DC";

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
        var last = words.ConvertAll(w => product.FindLastIndex(p => IsWordOrItsEnd(p, w)));
        return last.Count > 0
            && !last.Contains(-1)
            && product[(last.Max() + 1)..].TrueForAll(OnlyDescribes)
            && !product[..last.Max()].Where((_, i) => !last.Contains(i)).Any(IsFlavouredKind);
    }

    /// <summary>
    /// Whether the product word is the item's word or a compound of it. What stands in front must
    /// have a vowel to be a word of its own: "VOLLMILCH" is milk, "SCHWEIN" is no "WEIN".
    /// </summary>
    private static bool IsWordOrItsEnd(string productWord, string word) =>
        productWord == word
        || (word.Length >= MinCompoundEnd
            && productWord.EndsWith(word, StringComparison.Ordinal)
            && productWord[..^word.Length].Any(Vowels.Contains));

    private static bool OnlyDescribes(string word) =>
        word.Length < ScannedProductLines.MinWordLength
        || word.Any(char.IsDigit)
        || Descriptions.Contains(word)
        || Array.Exists(Inflections, e => word.EndsWith(e, StringComparison.Ordinal) && DescribingAdjectives.Contains(word[..^e.Length]))
        || IsClaim(word);

    /// <summary>"EIS" only as a whole word: it is also the end of "REIS".</summary>
    private static bool IsFlavouredKind(string word) =>
        word == "EIS"
        || Array.Exists(FlavouredKinds, k => word.EndsWith(k, StringComparison.Ordinal));

    /// <summary>The words before the first connector; all of them when the name starts with one.</summary>
    private static List<string> MainPart(List<string> words)
    {
        var end = words.FindIndex(Connectors.Contains);
        return end > 0 ? words[..end] : words;
    }

    private static bool IsClaim(string word) =>
        word == "BIO"
        || Array.Exists(ClaimStems, s => word.StartsWith(s, StringComparison.Ordinal))
        || Array.Exists(Inflections, e => word.EndsWith("FREI" + e, StringComparison.Ordinal));
}
