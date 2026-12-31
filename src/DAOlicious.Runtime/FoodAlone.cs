using System.Text.RegularExpressions;

namespace DAOlicious.Data;

/// <summary>
/// The word a step uses for a food the list names by a piece or with a describing word ("Knoblauch" for
/// "Knoblauchzehen", "Gouda" for "Junger Gouda"). A guess from the spelling, so it stays away from words that can mean a kept line.
/// </summary>
internal static partial class FoodAlone
{
    /// <summary>
    /// The food alone where one of the <paramref name="names"/> (of a left-out or a swapped line) says a
    /// piece of it or describes it: a step says "Knoblauch" where the list said "Knoblauchzehen",
    /// "Oliven" where it said "Schwarze Oliven".
    /// Not when the step could mean a kept line (<paramref name="kept"/> may hold every line,
    /// <see cref="CouldMean"/>).
    /// </summary>
    public static IReadOnlyList<string> Of(IReadOnlyList<string> names, IReadOnlyList<string> kept)
    {
        // Own is a line with exactly one of the names or with a whole described one in it ("pitted black olives").
        // A bare name is not enough: "Getrocknete Tomaten" stays another line although the flag of
        // "Frische Tomaten" goes by "tomate" too.
        var described = names.Where(n => n.Contains(' ', StringComparison.Ordinal) || Shorter(n).Any()).ToList();
        var others = kept
            .Where(k => !names.Contains(k, StringComparer.OrdinalIgnoreCase) && !described.Any(n => k.Contains(n, StringComparison.OrdinalIgnoreCase)))
            .ToList();
        return [.. names
            .SelectMany(Shorter)
            .Where(food => !names.Contains(food, StringComparer.OrdinalIgnoreCase) && !others.Any(k => CouldMean(food, k)))
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// True when a step's <paramref name="food"/> could mean the kept <paramref name="line"/>, in
    /// singular or plural ("Zwiebeln" and "Zwiebel", "Äpfel" and "Apfel", "Knoblauch" and "Knoblauchpulver").
    /// An oil is never called by its food alone, and olives often stand next to olive oil; only an oil can mean an oil.
    /// </summary>
    internal static bool CouldMean(string food, string line)
    {
        if (Egg().IsMatch(food) && Egg().IsMatch(line))
        {
            return true;
        }

        food = WithoutUmlauts(food);
        var stems = Endings
            .Where(e => food.Length - e.Length > 3 && food.EndsWith(e, StringComparison.OrdinalIgnoreCase))
            .Select(e => food[..^e.Length])
            .ToList();
        var named = food.EndsWith("ol", StringComparison.OrdinalIgnoreCase)
            ? line
            : string.Join(' ', line.Split(' ').Where(w => !w.TrimEnd(',').EndsWith("öl", StringComparison.OrdinalIgnoreCase)));
        return stems.Any(stem => WithoutUmlauts(named).Contains(stem, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>"Äpfel" → "Apfel": a plural can change the vowel.</summary>
    private static string WithoutUmlauts(string name) => name
        .Replace("ä", "a", StringComparison.OrdinalIgnoreCase)
        .Replace("ö", "o", StringComparison.OrdinalIgnoreCase)
        .Replace("ü", "u", StringComparison.OrdinalIgnoreCase)
        .Replace("ß", "ss", StringComparison.OrdinalIgnoreCase);

    /// <summary>An egg or a part of one: too short for the stems, and "ei" stands in many other words.</summary>
    [GeneratedRegex(@"(?<!\p{L})(?:hühner|wachtel|bio|freiland)?ei(?:ern?|gelbe?|weiße?|weiss|dotter|klar)?s?(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Egg();

    /// <summary>
    /// "Knoblauchzehen" → "Knoblauch", "Schwarze Oliven" → "Oliven", "Frische Knoblauchzehen" → both
    /// shorter forms; none for a stock cube: the step's "Gemüsebrühe" is the liquid, still needed.
    /// </summary>
    private static IEnumerable<string> Shorter(string name)
    {
        var described = Describing().Match(name);
        var plain = name[described.Length..];
        var piece = AdaptedRecipe.PieceWords.Where(p => plain.EndsWith(p, StringComparison.OrdinalIgnoreCase)).MaxBy(p => p.Length);
        if (described.Success && IsFood(plain) && !IsGroup(plain, described))
        {
            yield return plain;
        }

        if (piece is not null && plain[..^piece.Length].Trim() is var whole && IsFood(whole) && !IsGroup(whole, described))
        {
            yield return whole;
        }
    }

    /// <summary>True when the words cut off in front of <paramref name="food"/> told which of a group it is.</summary>
    private static bool IsGroup(string food, Match described) =>
        (described.Success && Is(GroupWords, food)) || (described.Groups["more"].Success && Is(ColouredGroupWords, food));

    private static bool IsFood(string food) =>
        food.Length > 3 && !Is(GeneralWords, food) && !Stocks.Any(s => food.EndsWith(s, StringComparison.OrdinalIgnoreCase));

    /// <summary>The endings of a name, and the plural of "Kürbis" ("Kürbis|se").</summary>
    private static readonly string[] Endings = [.. AdaptedRecipe.Endings, "se"];

    /// <summary>
    /// True when the last word of <paramref name="food"/> is one of <paramref name="words"/>, also with an ending
    /// ("Schokoladen|stücke") or as a plural that changes the vowel ("Nüsse", "Würste").
    /// </summary>
    private static bool Is(string[] words, string food)
    {
        var word = WithoutUmlauts(food[(food.LastIndexOf(' ', StringComparison.Ordinal) + 1)..]);
        return words.Select(WithoutUmlauts).Any(w =>
            word.StartsWith(w, StringComparison.OrdinalIgnoreCase) && Endings.Contains(word[w.Length..], StringComparer.OrdinalIgnoreCase));
    }

    /// <summary>Colours, without their ending.</summary>
    internal const string Colours = "grün|schwarz|rot|gelb|weiß|weiss|braun";

    /// <summary>Age, state, size and origin, without their ending.</summary>
    internal const string Descriptions = "jung|mittelalt|alt|gereift|reif|frisch|getrocknet|luftgetrocknet|gedörrt"
        + "|geräuchert|gehackt|gerieben|gemahlen|geröstet|gebeizt|eingelegt|mariniert|gekocht|geschält|passiert|klein|groß|gross|ganz|mild|scharf"
        + "|griechisch|italienisch|spanisch|fettarm|festkochend|mehligkochend";

    /// <summary>
    /// Describing words in front of a food that a step mostly drops: colour, age, state, size, origin.
    /// Only words that leave the food what it is: "Saure Sahne" and "Vegane Butter" are other foods.
    /// </summary>
    [GeneratedRegex("^(?:(?:" + Colours + "|(?<more>" + Descriptions + "))(?:e|er|es) )+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Describing();

    /// <summary>
    /// Words that stand in a step for the dish ("Die Lasagne servieren") or for a whole group a kept line
    /// can belong to under another name ("Mit Wein ablöschen" for the Riesling), never for one left-out line.
    /// </summary>
    private static readonly string[] GeneralWords =
    [
        "Teig", "Sauce", "Soße", "Salat", "Lasagne", "Pizza", "Curry", "Kuchen", "Torte", "Gebäck", "Grütze", "Pesto",
        "Burger", "Sandwich", "Toast", "Raclette", "Fondue", "Guss", "Tortenguss",
        "Strudel", "Auflauf", "Gratin", "Quiche", "Tarte", "Eintopf", "Risotto", "Omelett", "Omelette", "Pfannkuchen", "Crêpe",
        "Muffin", "Taco", "Füllung", "Masse", "Mischung",
        "Käse", "Schokolade", "Schoggi", "Kuvertüre", "Couverture", "Wein", "Essig", "Salz", "Brot", "Reis", "Nudel", "Pasta",
        "Fleisch", "Geflügel", "Filet", "Fisch", "Wurst", "Gemüse", "Kohl", "Obst", "Frucht", "Beere", "Kräuter", "Saft", "Limette",
    ];

    /// <summary>
    /// Groups that count as general only behind a describing word: "Getrocknete Pilze" says which of them, a step's
    /// "Pilze" may be the kept champignons. "Speckwürfel" is the only bacon of its recipe, so "Speck" means it.
    /// </summary>
    private static readonly string[] GroupWords =
    [
        "Waffel", "Keks", "Knödel", "Fladen", "Wrap", "Sahne", "Rahm", "Creme", "Crème",
        "Pilz", "Nuss", "Kern", "Korn", "Samen", "Flocke", "Getreide", "Müsli", "Hülsenfrucht",
        "Trockenfrucht", "Trockenobst", "Dörrobst", "Meeresfrucht", "Muschel", "Alge", "Sprosse",
        "Gewürz", "Schote", "Blatt", "Fett",
    ];

    /// <summary>Groups a colour already tells apart ("Weiße Rüben" are the turnips), general only behind another describing word.</summary>
    private static readonly string[] ColouredGroupWords = ["Brötchen", "Schinken", "Speck", "Rübe", "Kürbis"];

    /// <summary>What is left of a stock cube's name without its piece word ("Gemüsebrüh|würfel").</summary>
    private static readonly string[] Stocks = ["brüh", "brühe", "bouillon", "suppe", "suppen", "fond"];
}
