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
        // Own is only a line with exactly this name or with the whole described one: "Getrocknete Tomaten"
        // stays another line although the flag of "Frische Tomaten" goes by "tomate" too.
        var others = kept.Where(k => !names.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList();
        return [.. names
            .SelectMany(name => Shorter(name).Where(food => !others.Any(k => !k.Contains(name, StringComparison.OrdinalIgnoreCase) && CouldMean(food, k))))
            .Where(food => !names.Contains(food, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// True when a step's <paramref name="food"/> could mean the kept <paramref name="line"/>, in
    /// singular or plural ("Zwiebeln" and "Zwiebel", "Äpfel" and "Apfel", "Knoblauch" and "Knoblauchpulver").
    /// An oil is never called by its food alone, and olives often stand next to olive oil.
    /// </summary>
    internal static bool CouldMean(string food, string line)
    {
        if (Egg().IsMatch(food) && Egg().IsMatch(line))
        {
            return true;
        }

        food = WithoutUmlauts(food);
        var stems = AdaptedRecipe.Endings
            .Where(e => food.Length - e.Length > 3 && food.EndsWith(e, StringComparison.OrdinalIgnoreCase))
            .Select(e => food[..^e.Length])
            .ToList();
        var named = string.Join(' ', line.Split(' ').Where(w => !w.TrimEnd(',').EndsWith("öl", StringComparison.OrdinalIgnoreCase)));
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
        var plain = Describing().Replace(name, "");
        var piece = AdaptedRecipe.PieceWords.Where(p => plain.EndsWith(p, StringComparison.OrdinalIgnoreCase)).MaxBy(p => p.Length);
        return new[] { plain, plain[..^(piece?.Length ?? 0)].Trim() }.Where(food => food.Length > 3
            && food.Length < name.Length
            && !IsGeneral(food[(food.LastIndexOf(' ', StringComparison.Ordinal) + 1)..])
            && !Stocks.Any(s => food.EndsWith(s, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>One of <see cref="GeneralWords"/>, also with an ending ("Schokoladen|stücke").</summary>
    private static bool IsGeneral(string word) =>
        GeneralWords.Any(g => word.StartsWith(g, StringComparison.OrdinalIgnoreCase) && AdaptedRecipe.Endings.Contains(word[g.Length..], StringComparer.OrdinalIgnoreCase));

    /// <summary>
    /// Describing words in front of a food that a step mostly drops: colour, age, state, size, origin.
    /// Only words that leave the food what it is: "Saure Sahne" and "Vegane Butter" are other foods.
    /// </summary>
    [GeneratedRegex("^(?:(?:grün|schwarz|rot|gelb|weiß|weiss|braun|jung|mittelalt|alt|gereift|reif|frisch|getrocknet|luftgetrocknet|gedörrt"
        + "|geräuchert|gehackt|gerieben|gemahlen|geröstet|gebeizt|eingelegt|mariniert|gekocht|geschält|passiert|klein|groß|gross|ganz|mild|scharf"
        + "|griechisch|italienisch|spanisch|fettarm|festkochend|mehligkochend)(?:e|er|es) )+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Describing();

    /// <summary>
    /// Words that stand in a step for the dish ("Die Lasagne servieren") or for a whole group a kept line
    /// can belong to under another name ("Mit Wein ablöschen" for the Riesling), never for one left-out line.
    /// </summary>
    private static readonly string[] GeneralWords =
    [
        "Teig", "Sauce", "Soße", "Salat", "Lasagne", "Pizza", "Curry", "Kuchen", "Torte", "Gebäck", "Grütze", "Pesto",
        "Burger", "Sandwich", "Toast", "Raclette", "Fondue", "Guss", "Tortenguss",
        "Strudel", "Auflauf", "Gratin", "Quiche", "Tarte", "Eintopf", "Risotto", "Omelett", "Omelette", "Pfannkuchen", "Crêpe", "Waffel",
        "Muffin", "Keks", "Knödel", "Fladen", "Brötchen", "Wrap", "Taco", "Füllung", "Masse", "Mischung",
        "Käse", "Sahne", "Rahm", "Creme", "Crème", "Schokolade", "Schoggi", "Kuvertüre", "Couverture", "Wein", "Essig", "Salz", "Brot", "Reis", "Nudel", "Pasta",
        "Fleisch", "Geflügel", "Filet", "Fisch", "Wurst", "Gemüse", "Kohl", "Obst", "Frucht", "Früchte", "Beere", "Kräuter", "Saft", "Limette",
        "Pilz", "Nuss", "Nüsse", "Kern", "Korn", "Körner", "Samen", "Flocke", "Getreide", "Müsli", "Hülsenfrucht", "Hülsenfrüchte",
        "Trockenfrucht", "Trockenfrüchte", "Trockenobst", "Dörrobst", "Meeresfrucht", "Meeresfrüchte", "Muschel", "Alge", "Sprosse",
        "Schinken", "Speck", "Rübe", "Kürbis", "Gewürz", "Schote", "Blatt", "Blätter", "Fett",
    ];

    /// <summary>What is left of a stock cube's name without its piece word ("Gemüsebrüh|würfel").</summary>
    private static readonly string[] Stocks = ["brüh", "brühe", "bouillon", "suppe", "suppen", "fond"];
}
