using System.Buffers;

namespace DAOlicious.Domain;

/// <summary>
/// Spellings of the same food ("Klementine" and "Clementine", "Grieß" and "Griess") folded onto
/// one form, for comparing what a person typed with the names of a recipe. The result is a
/// comparison key and is never shown or stored: every name keeps the spelling it was written in.
/// </summary>
/// <remarks>
/// Only spellings of one word belong here, no second names ("Rüebli" for "Karotte") and nothing
/// that is another food elsewhere ("Marone" is also a mushroom): the key also lifts a load
/// (<see cref="IntoleranceSettings.Tolerates"/>). The variants are found inside longer words too,
/// so check a new one against the words it could be a part of.
/// </remarks>
internal static class FoodSpelling
{
    /// <summary>Variant and common form, applied in this order, all lower case and after <see cref="Letters"/>.</summary>
    private static readonly (string Variant, string Common)[] Words =
    [
        ("amaranth", "amarant"),
        ("avokado", "avocado"),
        ("beete", "bete"),
        ("brokkoli", "broccoli"),
        ("bulghur", "bulgur"),
        ("boulgour", "bulgur"),
        ("boulghour", "bulgur"),
        ("cacao", "kakao"),
        ("caramel", "karamel"),
        ("karamell", "karamel"),
        ("casein", "kasein"),
        ("chilli", "chili"),
        ("cocos", "kokos"),
        ("krevette", "crevette"),
        ("curcuma", "kurkuma"),
        ("fructose", "fruktose"),
        ("glucose", "glukose"),
        ("griess", "gries"),
        ("halwa", "halva"),
        ("houmous", "hummus"),
        ("humus", "hummus"),
        ("yoghurt", "joghurt"),
        ("yogurt", "joghurt"),
        ("jogurt", "joghurt"),
        ("klementine", "clementine"),
        ("konjak", "konjac"),
        ("kouskous", "couscous"),
        ("kuskus", "couscous"),
        ("lactose", "laktose"),
        ("marroni", "maroni"),
        ("mozarella", "mozzarella"),
        ("muesli", "m\u00fcsli"),
        ("m\u00fcesli", "m\u00fcsli"),
        ("pekan", "pecan"),
        ("pecann", "pecan"),
        ("ruccola", "rucola"),
        ("rukola", "rucola"),
        ("sosse", "sauce"),
        ("soya", "soja"),
        ("tunfisch", "thunfisch"),
        ("tsatsiki", "zaziki"),
        ("tzatziki", "zaziki"),
        ("tzaziki", "zaziki"),
        ("zatziki", "zaziki"),
        ("vodka", "wodka"),
    ];

    /// <summary>
    /// The Swiss "ss" and the accents a keyboard makes people leave out. Umlauts stay: "ä" and
    /// "a" tell words apart.
    /// </summary>
    private static readonly (string Variant, string Common)[] Letters =
    [
        ("\u00df", "ss"), ("\u00e1", "a"), ("\u00e0", "a"), ("\u00e2", "a"), ("\u00e9", "e"), ("\u00e8", "e"), ("\u00ea", "e"),
        ("\u00ed", "i"), ("\u00ee", "i"), ("\u00f3", "o"), ("\u00f4", "o"), ("\u00fa", "u"), ("\u00fb", "u"), ("\u00e7", "c"), ("\u00f1", "n"),
    ];

    /// <summary>Checked first: most names hold no variant, and the list view compares thousands per page.</summary>
    private static readonly SearchValues<char> AnyLetter = SearchValues.Create([.. Letters.Select(l => l.Variant[0])]);
    private static readonly SearchValues<string> AnyWord =
        SearchValues.Create([.. Words.Select(w => w.Variant)], StringComparison.Ordinal);

    /// <summary>The comparison key of a lower-case name.</summary>
    public static string Fold(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var plain = text.AsSpan().ContainsAny(AnyLetter) ? Replace(text, Letters) : text;
        return plain.AsSpan().ContainsAny(AnyWord) ? Replace(plain, Words) : plain;
    }

    /// <summary>
    /// Whether a lower-case word, also in its plural, ends in an accent <see cref="Fold"/> removes
    /// ("maté", "rosés"). Folded, it would be the tail of unrelated words ("mate" in "tomate").
    /// </summary>
    public static bool EndsInAccent(string word)
    {
        ArgumentNullException.ThrowIfNull(word);
        var singular = word.AsSpan().TrimEnd('s');
        return singular.Length > 0 && singular[^1] != '\u00df' && AnyLetter.Contains(singular[^1]);
    }

    private static string Replace(string text, (string Variant, string Common)[] spellings) =>
        spellings.Aggregate(text, (name, s) => name.Replace(s.Variant, s.Common, StringComparison.Ordinal));
}
