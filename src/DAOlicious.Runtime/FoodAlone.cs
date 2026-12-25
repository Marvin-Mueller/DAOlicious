namespace DAOlicious.Data;

/// <summary>
/// The word a step uses for a left-out food the list names by a piece or a colour ("Knoblauch" for
/// "Knoblauchzehen"). A guess from the spelling, so it stays away from words that can mean a kept line.
/// </summary>
internal static class FoodAlone
{
    /// <summary>
    /// The food alone where a left-out name says a piece or a colour of it: a step
    /// says "Knoblauch" where the list said "Knoblauchzehen", "Oliven" where it said "Schwarze Oliven".
    /// Not when the step could mean a kept line (<paramref name="kept"/> may hold every line,
    /// <see cref="CouldMean"/>).
    /// </summary>
    public static IReadOnlyList<string> Of(IReadOnlyList<string> leftOut, IReadOnlyList<string> kept)
    {
        var others = kept.Where(k => !leftOut.Any(n => k.Contains(n, StringComparison.OrdinalIgnoreCase))).ToList();
        return [.. leftOut
            .Select(Name).OfType<string>()
            .Where(food => !leftOut.Contains(food, StringComparer.OrdinalIgnoreCase) && !others.Any(k => CouldMean(food, k)))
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
    /// "Knoblauchzehen" → "Knoblauch", "Schwarze Oliven" → "Oliven"; null when the name has neither
    /// piece nor colour, and for a stock cube: the step's "Gemüsebrühe" is the liquid, still needed.
    /// </summary>
    private static string? Name(string name)
    {
        var space = name.IndexOf(' ', StringComparison.Ordinal);
        var piece = AdaptedRecipe.PieceWords.Where(p => name.EndsWith(p, StringComparison.OrdinalIgnoreCase)).MaxBy(p => p.Length);
        var food = space > 0 && Colours.Contains(name[..space], StringComparer.OrdinalIgnoreCase)
            ? name[(space + 1)..]
            : name[..^(piece?.Length ?? name.Length)].Trim();
        return food is { Length: > 3 }
            && !IsGeneral(food[(food.LastIndexOf(' ', StringComparison.Ordinal) + 1)..])
            && !Stocks.Any(s => food.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                ? food
                : null;
    }

    /// <summary>One of <see cref="GeneralWords"/>, also with an ending ("Schokoladen|stücke").</summary>
    private static bool IsGeneral(string word) =>
        GeneralWords.Any(g => word.StartsWith(g, StringComparison.OrdinalIgnoreCase) && AdaptedRecipe.Endings.Contains(word[g.Length..], StringComparer.OrdinalIgnoreCase));

    /// <summary>Colours a list names and a step mostly drops ("Grüne Oliven", "die Oliven zugeben").</summary>
    private static readonly string[] Colours =
    [
        "grüne", "grüner", "grünes", "schwarze", "schwarzer", "schwarzes", "rote", "roter", "rotes",
        "gelbe", "gelber", "gelbes", "weiße", "weißer", "weißes", "weisse", "weisser", "weisses",
    ];

    /// <summary>
    /// Words that stand in a step for the dish ("Die Lasagne servieren") or for a whole group a kept line
    /// can belong to under another name ("Mit Wein ablöschen" for the Riesling), never for one left-out line.
    /// </summary>
    private static readonly string[] GeneralWords =
    [
        "Teig", "Sauce", "Soße", "Salat", "Lasagne", "Pizza", "Curry", "Kuchen", "Torte", "Gebäck", "Grütze", "Pesto",
        "Burger", "Sandwich", "Toast", "Raclette", "Fondue", "Guss", "Tortenguss",
        "Käse", "Schokolade", "Schoggi", "Kuvertüre", "Couverture", "Wein", "Essig", "Salz", "Brot", "Reis", "Nudel", "Pasta",
        "Fleisch", "Geflügel", "Filet", "Fisch", "Wurst", "Gemüse", "Kohl", "Obst", "Frucht", "Früchte", "Beere", "Kräuter", "Saft", "Limette",
    ];

    /// <summary>What is left of a stock cube's name without its piece word ("Gemüsebrüh|würfel").</summary>
    private static readonly string[] Stocks = ["brüh", "brühe", "bouillon", "suppe", "suppen", "fond"];
}
