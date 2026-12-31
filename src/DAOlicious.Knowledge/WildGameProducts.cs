using System.Text.RegularExpressions;

namespace DAOlicious.Knowledge;

/// <summary>
/// Dishes and products of the wild hare and the wild birds ("Wildhasenterrine", "Frikassee vom Wildhasen", "Wildgans-Topf").
/// The animal is certain, but not what else is in them, so its entry does not answer for the other allergens.
/// </summary>
internal static partial class WildGameProducts
{
    /// <summary>
    /// Whether the entry must not answer for the allergens. An allow list on purpose: whatever stands with the animal and
    /// is no cut of it, no word that adds nothing and no checked food may be a dish.
    /// </summary>
    /// <param name="key">The key of the trait entry.</param>
    /// <param name="name">The canonical name the entry was found in.</param>
    /// <param name="line">The recipe line; the name lacks what stands in a bracket or behind a comma.</param>
    /// <param name="addsNothing">Whether a single word says only how the animal is cut, cooked or sold.</param>
    /// <param name="isCheckedFood">Whether the allergens of a text that names a food are known.</param>
    public static bool LeavesOpen(string key, string name, string line, Func<string, bool> addsNothing, Func<string, bool> isCheckedFood) =>
        key == Pepper
            ? PepperStew().IsMatch(name)
            : Animal().IsMatch(key) && (MayBeADish(name, addsNothing, isCheckedFood) || MayBeADish(line, addsNothing, isCheckedFood));

    /// <summary>In "Wildhasen-Pfeffer" the spice is found next to the hare, and it is not all there is in the stew.</summary>
    private const string Pepper = "pfeffer";

    private const string Animals = "(?>wildhasen?|feldhasen?|wildtauben?|ringeltauben?|wildg(?:ans|änsen?|aensen?))";

    [GeneratedRegex($"^{Animals}(?:eintopf)?$", RegexOptions.CultureInvariant)]
    private static partial Regex Animal();

    private static bool MayBeADish(string text, Func<string, bool> addsNothing, Func<string, bool> isCheckedFood) =>
        PartBreak().Split(text).SelectMany(PiecesOf).Any(piece =>
        {
            var said = Word().Matches(piece.Text).Select(w => w.Value).Where(w => !IsTheAnimal(w) && !SaysHow().IsMatch(w) && !addsNothing(w)).ToList();
            return said.Count > 0 && (piece.WithAnimal || !(IsChecked(string.Join(' ', said)) || said.TrueForAll(IsChecked)));

            // Rating a food asks this class again. The food must be shorter than the text it stands in, so that this always ends,
            // also for a spelling of the animal that is not seen here.
            bool IsChecked(string food)
            {
                return food.Length < text.Length && isCheckedFood(food);
            }
        });

    /// <summary>
    /// The foods a part of the line names. What stands in front of the animal up to an "und" is said of it ("Salat mit Wildgans",
    /// "Frikassee vom Wildhasen"); behind it only up to the next small word ("Wildgans-Salat", but "Wildgans mit Rotkohl").
    /// </summary>
    private static IEnumerable<(string Text, bool WithAnimal)> PiecesOf(string part)
    {
        foreach (var piece in FoodBreak().Split(part))
        {
            if (WithAnimal().Match(piece) is not { Success: true } animal)
            {
                yield return (piece, false);
                continue;
            }

            var end = SmallWord().Match(piece, animal.Index + animal.Length) is { Success: true } next ? next.Index : piece.Length;
            yield return (piece[..end], true);
            foreach (var company in SmallWord().Split(piece[end..]))
            {
                yield return (company, false);
            }
        }
    }

    private static bool IsTheAnimal(string word) => WithAnimal().Match(word) is { Success: true, Index: 0 } animal
        && (animal.Groups["front"].Length == 0 || KeptOrSold().IsMatch(animal.Groups["front"].Value))
        && (animal.Groups["rest"].Length == 0 || SaysHow().IsMatch(animal.Groups["rest"].Value));

    [GeneratedRegex(@"[,;()\[\]:]|\s[–-]\s", RegexOptions.CultureInvariant)]
    private static partial Regex PartBreak();

    [GeneratedRegex(@"(?<!\p{L})(?:und|oder|sowie|plus|bzw\.?|beziehungsweise)(?!\p{L})|[+&/]", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FoodBreak();

    [GeneratedRegex(@"(?<!\p{L})(?:mit|samt|in|im|auf|an|am|aus|vom|von|für|zum|zur|ohne|bei|beim|nach|als)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SmallWord();

    [GeneratedRegex(@"\p{L}+", RegexOptions.CultureInvariant)]
    private static partial Regex Word();

    /// <summary>Also inside a word: the trait entry is found in "Jungwildgans" too.</summary>
    [GeneratedRegex($@"(?<front>\p{{L}}*?){Animals}(?<rest>\p{{L}}*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WithAnimal();

    /// <summary>What joined in front of the animal adds no other food: "Dosenwildhase", "Jungwildgans".</summary>
    [GeneratedRegex("^(?:dosen|b(?:ü|ue)chsen|konserven|räucher|raeucher|tiefkühl|tiefkuehl|tk|gefrier|frisch|bio|jung|zucht|edel|brat|haus)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex KeptOrSold();

    /// <summary>Cuts, what the butcher or the cook does without another food, and words that name nothing.</summary>
    [GeneratedRegex("""
        ^(?:(?:(?:ober|unter)?(?:keule|schenkel|schulter)n?|brust|brüste|brüstchen|brüstli|(?:brust|rücken|innen)?filets?|rücken|läufe?n?|lauf|hals|hälse
        |fleisch|braten|ragout|gulasch|geschnetzeltes|schnitzel|steaks?|medaillons?|kotelette?n?s?|plätzli|hack(?:fleisch)?|stücke?n?|teile?n?
        |leber|lebern|herz(?:en)?|mägen|magen|klein|karkassen?|knochen|haut|fett|hälften?)
        |(?:geschmort|gebraten|gegrillt|zerlegt|zerteilt|geteilt|portioniert|ausgenommen|ausgelöst|ausgebeint|entbeint|gerupft|gehäutet|enthäutet|abgezogen|pariert
        |tranchiert|halbiert|geviertelt|gesäubert|abgespült|abgetupft|aufgetaut|(?:küchen|brat|koch|ofen)fertig|gereift|abgehangen|geräuchert|mager|zimmerwarm|vorbereitet)(?:e[mnrs]?)?
        |mit|samt|in|im|auf|an|am|aus|vom|von|für|zum|zur|ohne|bei|beim|nach|als|d(?:er|ie|as|en|em|es)|ein(?:e[mnrs]?)?|jeweils|etwa|sehr|gut|noch|schon|bereits
        |metzger|jäger|händler|wildhändler|markt|region|personen|schmoren|ofen)$
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex SaysHow();

    [GeneratedRegex(@"hasen-pfeffer(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PepperStew();
}
