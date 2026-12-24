using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// A substitute's German name with the food in it, that food for the other languages, and what stands on
/// the shelf: the bake, or the food that gets a coating at home.
/// </summary>
public sealed record SwapName(string German, string Food, string ShelvedAs);

/// <summary>
/// "Glutenfrei Paniertes" and "Glutenfreier Kuchen" change only the coating or the dough, so their name keeps
/// the food of the line ("Glutenfrei panierte Zwiebelringe", "Glutenfreier Apfelkuchen"). Without it nobody
/// knows what to buy, and the shopping list adds up cutlets and onion rings. Only the name: the rating
/// goes by the plain one.
/// </summary>
public sealed partial class KnowledgeBase
{
    private const string JoiningWords = "(?:mit|ohne|aus|vom|von|in|im|auf|an|am|nach|zu|dazu|zum|zur|für)";

    private const string WithoutStarch = " ohne Weizenstärke";

    /// <summary>
    /// The plain name of a bake or of battered pieces, and the endings its adjective fits. A single "Cookie" does not go with "Glutenfreie".
    /// </summary>
    private static readonly (string Plain, string[] Nouns)[] SwapsByNoun =
    [
        ("Glutenfreier Kuchen", ["kuchen"]),
        ("Glutenfreie Torte", ["torte", "torten"]),
        ("Glutenfreier Strudel", ["strudel"]),
        ("Glutenfreie Gipfel", ["gipfel"]),
        ("Glutenfreie Wähe", ["wähe", "wähen"]),
        ("Glutenfreie Cookies", ["cookies"]),
        ("Glutenfreie Nuggets", ["nuggets"]),
    ];

    /// <summary>
    /// The name of the swap <paramref name="toDisplay"/> for the line shown as <paramref name="food"/>; null
    /// when the plain name stays: another kind of swap, or a food that names the grain itself ("Dinkelkuchen").
    /// <paramref name="raw"/> is the line as the recipe writes it: the shown name may have lost a second food.
    /// </summary>
    public SwapName? NameWithFood(string toDisplay, string food, string raw)
    {
        ArgumentNullException.ThrowIfNull(toDisplay);
        ArgumentNullException.ThrowIfNull(food);
        ArgumentNullException.ThrowIfNull(raw);

        var starch = toDisplay.EndsWith(WithoutStarch, StringComparison.Ordinal) ? WithoutStarch : string.Empty;
        var plain = toDisplay[..^starch.Length];
        food = food.Trim();
        // "Für die Gäste Kuchen": an adjective does not fit in front of such a name.
        return food.Contains("glutenfrei", StringComparison.OrdinalIgnoreCase) || LeadingPreposition().IsMatch(food) ? null : NameOfPlain(plain, food, raw, starch);
    }

    private SwapName? NameOfPlain(string plain, string food, string raw, string starch) =>
        plain == "Glutenfrei Paniertes" ? BreadedName(food, raw, starch) : BakeName(plain, food, starch);

    private SwapName? BreadedName(string line, string raw, string starch)
    {
        var (head, additions) = Parts(line);
        var breaded = BreadedWord().Match(head);
        // "Salat mit panierten Hähnchenstreifen": the coating is on the food behind "mit".
        if (!breaded.Success && !IsBreaded(head)
            && (additions.Any(CoatsAnotherFood) || (!BreadedWord().IsMatch(line) && !additions.Any(a => Coating().IsMatch(a)) && !CoatsShownFood(raw, head))))
        {
            return null;
        }

        // The adverb goes with the coating, not with the food: "knusprig panierte Garnelen" are prawns.
        // Without an ending the word in front may be the food: "Schnitzel paniert".
        var inflected = breaded.Groups["ending"].Success;
        var front = (inflected ? Adverb() : LowerCaseAdverb()).Replace(head[..breaded.Index], string.Empty);
        // "panierte und frittierte Garnelen" are prawns too.
        var behind = SecondState().Replace(head[(breaded.Index + breaded.Length)..], string.Empty).Trim(' ', ',');
        // "Pommes, Paniertes" and "Paniertes und Salat": the word is a food of its own, and nobody knows which.
        if (inflected && (behind.Length == 0 || JoiningStart().IsMatch(behind)))
        {
            return null;
        }

        var bare = PortionSize().Replace(front + behind, string.Empty).Trim(' ', ',');
        if (bare.Length == 0 || bare.Contains("paniert", StringComparison.OrdinalIgnoreCase) || HoldsGrain(bare, GrainRole.Breading))
        {
            return null;
        }

        bare = char.ToUpperInvariant(bare[0]) + bare[1..];
        // "Schnitzel, paniert" has no ending that fits in front of the food.
        if (!inflected)
        {
            var food = bare + TailOf(additions, onlyMadeOf: true);
            return JoiningWord().IsMatch(bare) ? null : new SwapName($"{food} mit glutenfreier Panade{starch}", food, bare);
        }

        var tail = TailOf(additions);
        var german = head.Insert(breaded.Index, "glutenfrei ").Replace(breaded.Value, LowerFirst(breaded.Value), StringComparison.Ordinal);
        return new SwapName(char.ToUpperInvariant(german[0]) + german[1..] + Joined(starch, tail), bare + tail, bare);
    }

    /// <summary>A second food ("mit Fischstäbchen") may be the breaded one; "mit Panierung" and "vom Schwein" belong to the first.</summary>
    private static bool CoatsAnotherFood(string addition) =>
        !Coating().IsMatch(addition) && (SecondFood().IsMatch(addition) || BreadedWord().IsMatch(LastState().Replace(addition, string.Empty)));

    private SwapName? BakeName(string plain, string line, string starch)
    {
        var nouns = SwapsByNoun.FirstOrDefault(s => s.Plain == plain).Nouns ?? [];
        var (head, additions) = Parts(LeadingCount().Replace(line, string.Empty));
        var tail = TailOf(additions);
        if (nouns.FirstOrDefault(n => head.EndsWith(n, StringComparison.OrdinalIgnoreCase)) is not { } noun
            || JoiningWord().IsMatch(head)
            || (head.Length == noun.Length && tail.Length == 0)
            || HoldsGrain(head[..^noun.Length].Trim(' ', '-')))
        {
            return null;
        }

        var adjective = plain[..(plain.IndexOf(' ', StringComparison.Ordinal) + 1)];
        return new SwapName(adjective + (LeadingAdjective().IsMatch(head) ? LowerFirst(head) : head) + Joined(starch, tail), head + tail, plain);
    }

    /// <summary>The food, and what the line adds to it, one part per joining word; what stands in brackets is left out.</summary>
    private static (string Head, string[] Additions) Parts(string line)
    {
        var parts = AdditionStart().Split(Bracket().Replace(line, string.Empty));
        return (parts[0].TrimEnd(' ', ','), [.. parts.Skip(1).Select(p => JoiningEnd().Replace(p, string.Empty).Trim(' ', ','))]);
    }

    /// <summary>
    /// The additions that say what to buy: what is in or on the food ("mit Äpfeln") and what it is made of ("aus Sellerie",
    /// "vom Schwein"), as long as that is no grain, dough or state ("aus Mürbeteig", "vom Vortag"). "ohne Ei" is left out:
    /// the runtime compares a swap's name with the foods a person does not tolerate, and would find the egg.
    /// </summary>
    private string TailOf(string[] additions, bool onlyMadeOf = false)
    {
        var kept = new List<string>();
        var followsDropped = false;
        foreach (var addition in additions.Select(a => LastState().Replace(a, string.Empty)))
        {
            var madeOf = MadeOfFood().IsMatch(addition);
            var says = (madeOf && !followsDropped && !StateOrDough().IsMatch(addition)) || With().IsMatch(addition);
            // "mit Panierung aus Eiern": the eggs belong to the coating that is gone.
            followsDropped = !says || Coating().IsMatch(addition) || HoldsGrain(addition);
            if (!followsDropped && (madeOf || !onlyMadeOf))
            {
                kept.Add(" " + addition);
            }
        }

        return string.Concat(kept);
    }

    private static string Joined(string starch, string tail) =>
        starch.Length > 0 && tail.Length > 0 ? $"{starch},{tail}" : starch + tail;

    private bool HoldsGrain(string food, GrainRole apartFrom = GrainRole.None) =>
        food.Length > 0 && traits.Match(food).EntriesInLine
            .Any(e => e.Contains.HasFlag(FoodTraits.Gluten) && (apartFrom == GrainRole.None || e.Grain != apartFrom));

    /// <summary>A food that always has a coating: "Fischstäbchen", "Cordon bleu".</summary>
    private bool IsBreaded(string food) =>
        food.Length > 0 && traits.Match(food).EntriesInLine.Any(e => e.Grain == GrainRole.Breading);

    private static string LowerFirst(string word) => char.ToLowerInvariant(word[0]) + word[1..];

    [GeneratedRegex(@"(?<!\p{L})paniert(?<ending>e[mnrs]?)?(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BreadedWord();

    /// <summary>"A und B" are two foods; "Auberginen- und Zucchinischeiben" are one name.</summary>
    [GeneratedRegex(@"(?<!-)\s(?:und|oder)(?!\p{L})|/", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoiningWord();

    /// <summary>The word in front of "paniert" that has no ending of an adjective; a noun or "TK" stays.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?!(?:und|oder|[Tt]iefgekühlt)\s)(?:^\p{L}|\p{Ll})\p{Ll}+(?<!e[mnrs]?)\s+$", RegexOptions.CultureInvariant)]
    private static partial Regex Adverb();

    [GeneratedRegex(@"(?<!\p{L})(?!(?:und|oder|tiefgekühlt)\s)\p{Ll}+(?<!e[mnrs]?)\s+$", RegexOptions.CultureInvariant)]
    private static partial Regex LowerCaseAdverb();

    [GeneratedRegex(@"^\s*(?:und|oder)\s+(?:frittiert|gebacken|gebraten|vorgebacken|vorgebraten|vorfrittiert|gewürzt|gefüllt|mariniert|tiefgekühlt|gefroren)e[mnrs]?(?=\s)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecondState();

    [GeneratedRegex(@"^(?:und|oder)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoiningStart();

    /// <summary>"Schnitzel à 150 g" would be a line of its own on the shopping list.</summary>
    [GeneratedRegex(@",?\s+(?:à|je|ca\.?|etwa)\s.*\d.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PortionSize();

    /// <summary>"Eine Torte" and "Rest Kuchen" say how much, not which one.</summary>
    [GeneratedRegex(@"^(?:eine?|rest)\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadingCount();

    [GeneratedRegex(@"\s?\([^)]*\)?", RegexOptions.CultureInvariant)]
    private static partial Regex Bracket();

    [GeneratedRegex(@"\s+(?=" + JoiningWords + @"\s)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex AdditionStart();

    [GeneratedRegex("^" + JoiningWords + @"\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadingPreposition();

    /// <summary>"mit Äpfeln und | ohne Zucker" ends with a word that joins nothing any more.</summary>
    [GeneratedRegex(@"[\s,]+(?:und|oder|aber)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoiningEnd();

    [GeneratedRegex(@"^mit\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex With();

    [GeneratedRegex(@"^(?:aus|vom|von)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MadeOfFood();

    [GeneratedRegex(@"^(?:mit|in|auf|an|zu|dazu)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SecondFood();

    [GeneratedRegex(@"teig(?!\p{L})|\d|^aus\sde[mr]\s|^\p{L}+\s(?:der\s)?(?:dies\p{L}+|eigen\p{L}+|gestern|vor(?:tag|abend)|bäcker|konditor|metzger|blech|grill|ofen|markt|supermarkt|theke|haus)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex StateOrDough();

    [GeneratedRegex(@"^(?:mit|in)\s(?:\p{L}+e[mnrs]?\s)?\p{L}*(?:panier(?:ung|mehl)|panade|brösel|krume|kruste|hülle|mehl|panko|cornflakes)\p{L}{0,2}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Coating();

    /// <summary>"vom Schwein, paniert": the state of the whole line, written last.</summary>
    [GeneratedRegex(@",?\s+paniert$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LastState();

    /// <summary>Adjectives that a display name writes with a capital only because they come first. "Schwarzwälder" keeps its own.</summary>
    [GeneratedRegex(@"^(?:vegan|vegetarisch|\p{L}+frei|trocken|klein|gro(?:ß|ss)|rund|frisch|saftig|gedeckt|gefüllt|warm|kalt|gebacken|tiefgekühlt|gekauft|fertig|hausgemacht|selbst ?ge(?:macht|backen))e[mnrs]?\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LeadingAdjective();
}
