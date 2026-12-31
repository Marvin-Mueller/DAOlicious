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
        var others = kept.Where(k => !names.Any(n => k.Contains(n, StringComparison.OrdinalIgnoreCase))).ToList();
        return [.. names
            .SelectMany(Shorter)
            .Where(food => !names.Contains(food, StringComparer.OrdinalIgnoreCase) && !others.Any(k => CouldMean(food, k)))
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// True when a step's <paramref name="food"/> could mean the kept <paramref name="line"/>, in
    /// singular or plural ("Zwiebeln" and "Zwiebel", "Knoblauch" and "Knoblauchpulver"). An oil is
    /// never called by its food alone, and olives often stand next to olive oil.
    /// </summary>
    private static bool CouldMean(string food, string line)
    {
        var stems = AdaptedRecipe.Endings
            .Where(e => food.Length - e.Length > 3 && food.EndsWith(e, StringComparison.OrdinalIgnoreCase))
            .Select(e => food[..^e.Length])
            .ToList();
        var named = string.Join(' ', line.Split(' ').Where(w => !w.TrimEnd(',').EndsWith("öl", StringComparison.OrdinalIgnoreCase)));
        return stems.Any(stem => named.Contains(stem, StringComparison.OrdinalIgnoreCase));
    }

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
        "Käse", "Sahne", "Rahm", "Creme", "Crème", "Schokolade", "Schoggi", "Kuvertüre", "Couverture", "Wein", "Essig", "Salz", "Brot", "Reis", "Nudel", "Pasta",
        "Fleisch", "Geflügel", "Filet", "Fisch", "Wurst", "Gemüse", "Kohl", "Obst", "Frucht", "Früchte", "Beere", "Kräuter", "Saft", "Limette",
    ];

    /// <summary>What is left of a stock cube's name without its piece word ("Gemüsebrüh|würfel").</summary>
    private static readonly string[] Stocks = ["brüh", "brühe", "bouillon", "suppe", "suppen", "fond"];
}
