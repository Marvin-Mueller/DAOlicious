using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// What a bare count counts: "4 dünne Scheiben Baguette" are slices (<paramref name="Unit"/>
/// "scheibe"), "6 Hälften Aprikosen" half pieces (<paramref name="Factor"/> 0.5, no unit).
/// </summary>
internal readonly record struct NutritionPortion(string? Unit, decimal Factor);

/// <summary>
/// Nouns of portion and shape in front of a food (ADR 0031). The parser finds a unit only right
/// behind the amount, so an adjective in between ("4 dünne Scheiben …") leaves the noun in the
/// name; read as an adjective it would turn slices into whole foods.
/// </summary>
internal static partial class NutritionPortions
{
    /// <summary>The unit a noun stands for, as the "units" of nutrition-foods.json name it.</summary>
    private static readonly Dictionary<string, string> Units = Spellings(
        ("scheibe", "scheiben tranche tranchen"), ("stueck", "stuecke stuecken stueckchen stk"), ("blatt", "blaetter blaettchen"),
        ("streifen", ""), ("roeschen", ""), ("ecke", "ecken"), ("wuerfel", "wuerfelchen"), ("spalte", "spalten"),
        ("schnitz", "schnitze"), ("ring", "ringe"), ("tropfen", ""), ("paar", ""), ("portion", "portionen"),
        ("zehe", "zehen"), ("stange", "stangen"), ("zweig", "zweige"), ("stiel", "stiele"), ("staengel", ""),
        ("knolle", "knollen"), ("kopf", "koepfe"), ("kugel", "kugeln"), ("staude", "stauden"), ("rippe", "rippen"),
        ("filet", "filets"), ("dose", "dosen buechse buechsen"), ("glas", "glaeser"), ("becher", ""), ("packung", "packungen"),
        ("paeckchen", ""), ("flasche", "flaschen"), ("bund", "buende"), ("handvoll", ""), ("topf", "toepfe"),
        ("block", "bloecke"), ("tafel", "tafeln"), ("rolle", "rollen"), ("schuss", ""), ("tasse", "tassen"),
        ("liter", ""), ("kg", "kilo"), ("el", "essloeffel"), ("tl", "teeloeffel"));

    private static readonly Dictionary<string, decimal> Fractions = new(StringComparer.Ordinal)
    {
        ["halb"] = 0.5m,
        ["halbe"] = 0.5m,
        ["halber"] = 0.5m,
        ["halbes"] = 0.5m,
        ["halben"] = 0.5m,
        ["haelfte"] = 0.5m,
        ["haelften"] = 0.5m,
        ["drittel"] = 1m / 3m,
        ["viertel"] = 0.25m,
        ["achtel"] = 0.125m,
    };

    /// <summary>Beginnings of adjectives, for lines that capitalise them ("2 Rote Zwiebeln").</summary>
    private static readonly string[] KnownAdjectives =
        ["rot", "gelb", "gruen", "weiss", "schwarz", "braun", "blau", "violett", "bunt", "hell", "dunkel", "klein", "gross",
         "mittel", "dick", "duenn", "lang", "kurz", "reif", "frisch", "fest", "weich", "hart", "zart", "roh", "jung", "alt", "neu",
         "suess", "sauer", "saure", "scharf", "mild", "ganz", "rund", "flach", "fein", "grob", "schoen", "saftig", "unbehandelt",
         "ungeschaelt", "halb", "italienisch", "griechisch", "schweizer", "deutsch", "getrocknet", "gekocht", "geschaelt",
         "geraeuchert", "gehackt", "gewuerfelt", "gerieben", "tiefgekuehlt", "gefroren", "vegan"];

    /// <summary>Packs whose usual weight a "small" or "large" one does not have.</summary>
    private static readonly HashSet<string> Packs =
        [with(StringComparer.Ordinal), "wuerfel", "dose", "glas", "becher", "packung", "flasche"];

    /// <summary>
    /// The portion a line without a parsed unit counts, or null for whole pieces. Reads the words
    /// between the amount and the food.
    /// </summary>
    public static NutritionPortion? Read(string line)
    {
        var factor = 1m;
        var found = false;
        foreach (var word in Words(LeadingAmount().Replace(line, string.Empty, 1)))
        {
            var name = NutritionKnowledge.Normalize(word);
            if (Fractions.TryGetValue(name, out var fraction))
            {
                factor *= fraction;
                found = true;
            }
            else if (Units.TryGetValue(name, out var unit))
            {
                return new NutritionPortion(unit, factor);
            }
            else if (!LooksLikeAdjective(name) || (char.IsUpper(word[0]) && !IsKnownAdjective(name)))
            {
                break;
            }
        }

        return found ? new NutritionPortion(null, factor) : null;
    }

    /// <summary>
    /// The name without the portion in front of it ("duenne scheiben rote paprika" -> "rote
    /// paprika"); a name that is only a portion stays.
    /// </summary>
    public static string WithoutPortion(string normalizedName)
    {
        var words = normalizedName.Split(' ');
        for (var i = 0; i < words.Length - 1; i++)
        {
            if (Units.ContainsKey(words[i]))
            {
                return string.Join(' ', words[(i + 1)..]);
            }

            if (Fractions.ContainsKey(words[i]))
            {
                return WithoutPortion(string.Join(' ', words[(i + 1)..]));
            }

            if (!LooksLikeAdjective(words[i]))
            {
                break;
            }
        }

        return normalizedName;
    }

    /// <summary>
    /// true when one of the <paramref name="adjectives"/> in front of the food is written as a noun
    /// this class does not know: nobody can say what such a count counts.
    /// </summary>
    public static bool HasUnknownNoun(string line, IReadOnlyCollection<string> adjectives) =>
        adjectives.Count > 0 && Words(line)
            .Where(w => char.IsUpper(w[0]))
            .Select(NutritionKnowledge.Normalize)
            .Any(w => adjectives.Contains(w) && !IsKnownAdjective(w));

    /// <summary>
    /// "1 kleines Stück Sellerie" and "2 Stücke Sellerie" are parts, "2 Stück Zwiebeln" are two onions.
    /// Only a noun in front of the food says so: "2 Karotten, in Stücke geschnitten" are two carrots.
    /// </summary>
    public static bool IsPieceOfAFood(string line) => PieceOfAFood().IsMatch(LeadingAmount().Replace(line, string.Empty, 1));

    /// <summary>"2 kleine Würfel Butter" are not two packs of butter, "1 große Dose" not the usual tin.</summary>
    public static bool IsUnusualPack(string line, string unit) => Packs.Contains(unit) && SizedAmount().IsMatch(line);

    /// <summary>true for a word with the ending of a German attributive adjective.</summary>
    public static bool LooksLikeAdjective(string word) =>
        word.Length > 3 && word.All(char.IsLetter) && NutritionKnowledge.AdjectiveEndings.Any(e => word.EndsWith(e, StringComparison.Ordinal));

    private static bool IsKnownAdjective(string word) =>
        KnownAdjectives.Any(a => word.StartsWith(a, StringComparison.Ordinal));

    private static IEnumerable<string> Words(string line) =>
        line.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w.Trim(',', ';', '(', ')', '.', ':')).Where(w => w.Length > 0);

    private static Dictionary<string, string> Spellings(params (string Unit, string Others)[] nouns) =>
        nouns.SelectMany(n => n.Others.Split(' ', StringSplitOptions.RemoveEmptyEntries).Prepend(n.Unit).Select(s => (Spelling: s, n.Unit)))
            .ToDictionary(p => p.Spelling, p => p.Unit, StringComparer.Ordinal);

    [GeneratedRegex(@"^\s*(?:(?:ca|etwa|circa|rund|ungefähr)\b\.?\s*)?[\d\s.,/½¼¾⅓⅔⅛–-]*(?:x\s)?", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadingAmount();

    [GeneratedRegex(@"^(?:(?:\p{L}+(?:e|er|es|en|em)|kl\.|gr\.)\s+)*(?:Stücken?\b|Stückchen\b|(?<=es\s+)Stück\b)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PieceOfAFood();

    [GeneratedRegex(@"^[^\p{L}]*(?:(?:kleine|gro(?:ß|ss)e)[nrs]?\b|(?:kl|gr)\.)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SizedAmount();
}
