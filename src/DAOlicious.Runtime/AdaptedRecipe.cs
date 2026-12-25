namespace DAOlicious.Data;

/// <summary>A piece of a line or step: plain text, or an original name with its substitute.</summary>
/// <param name="Text">The text as written in the recipe.</param>
/// <param name="Substitute">Set when <paramref name="Text"/> names an original that is replaced; null = plain text.</param>
/// <param name="Ratio">Amount of the substitute per amount of the original; a step names it when it is not 1,
/// because an amount written in the step ("200 g Mehl") stays the original's.</param>
/// <param name="InUnit">Set when the substitute is measured in its own unit ("¾ TL statt 6 Blatt"); the step names that instead of the ratio.</param>
/// <param name="LeftOut">True when <paramref name="Text"/> names an ingredient the adapted view leaves out (a step only).</param>
public sealed record AdaptedSegment(string Text, string? Substitute = null, double Ratio = 1.0, UnitSwapDto? InUnit = null, bool LeftOut = false)
{
    /// <summary>True when the substitute is used in another amount than the original.</summary>
    public bool HasRatio => Substitute is not null && InUnit is null && Math.Abs(Ratio - 1.0) > 0.001;
}

/// <summary>One original and its substitute, with every name the original goes by in the text.</summary>
/// <param name="Original">Name shown for the original ("Sahne").</param>
/// <param name="Substitute">Substitute as shown ("Laktosefreie Sahne").</param>
/// <param name="Names">Names to look for: canonical name and shown name of the flag.</param>
/// <param name="Ratio">Amount of the substitute per amount of the original.</param>
/// <param name="Units">The substitute in its own unit for originals in given units; empty = none.</param>
/// <param name="InUnit">The unit change the recipe's own line used, so steps and cooking mode name it.</param>
/// <param name="Icon">The substitute's own drawn icon; null = none.</param>
public sealed record AdaptedSwap(
    string Original, string Substitute, IReadOnlyList<string> Names, double Ratio,
    IReadOnlyList<UnitSwapDto>? Units = null, UnitSwapDto? InUnit = null, string? Icon = null)
{
    /// <summary>How much of the substitute, in which unit, for a line of <paramref name="amount"/> <paramref name="unit"/>.</summary>
    public SubstituteMeasure MeasureFor(string? unit, double? amount) => SubstituteMeasure.For(Units, Ratio, unit, amount);
}

/// <summary>An ingredient line of the adapted view.</summary>
/// <param name="Index">Position of the line in <see cref="RecipeDetail.Ingredients"/>.</param>
/// <param name="Segments">The line with the amount scaled by the substitute's ratio and the original's name replaced.</param>
/// <param name="Original">What the line used to say ("Sahne"), for "statt Sahne".</param>
/// <param name="Icon">The substitute's own drawn icon, never the original's; null = none.</param>
public sealed record AdaptedLine(int Index, IReadOnlyList<AdaptedSegment> Segments, string Original, string? Icon = null);

/// <summary>
/// The recipe as the party of "Today for" can cook it, derived from stored data only
/// (ADR 0034, stage 15b): the substitutes the evaluation already picked replace their
/// originals in the ingredient lines (amount × the substitute's ratio), and steps that name an
/// original by a whole word get the substitute next to it. No LLM, no knowledge base, no I/O.
/// </summary>
/// <param name="Lines">The ingredient lines that changed.</param>
/// <param name="Steps">Every step, split at the originals it names.</param>
/// <param name="Swaps">The substitutes in use, so other surfaces can mark their own pieces of a
/// step the same way (cooking mode splits steps into screens and timers, stage 15d).</param>
public sealed record AdaptedRecipe(
    IReadOnlyList<AdaptedLine> Lines,
    IReadOnlyList<IReadOnlyList<AdaptedSegment>> Steps,
    IReadOnlyList<AdaptedSwap> Swaps)
{
    /// <summary>Number of ingredient lines that changed.</summary>
    public int ChangedLines => Lines.Count;

    /// <summary>Number of steps that name at least one substitute.</summary>
    public int ChangedSteps => Steps.Count(s => s.Any(p => p.Substitute is not null));

    /// <summary>The changed line at an ingredient index, or null.</summary>
    public AdaptedLine? LineAt(int index) => Lines.FirstOrDefault(l => l.Index == index);

    /// <summary>The substitute in use for the food of <paramref name="flag"/>, or null when its line stays or goes without one.</summary>
    public AdaptedSwap? SwapOf(FlaggedIngredientDto flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return flag.Via is null ? Swaps.FirstOrDefault(s => s.Names.SequenceEqual(NamesOf(flag), StringComparer.OrdinalIgnoreCase)) : null;
    }

    /// <summary>A piece of a step (a cooking-mode screen, a text part between timers) marked like <see cref="Steps"/>.</summary>
    public IReadOnlyList<AdaptedSegment> MarkStep(string text) => Mark(text, Swaps);

    /// <summary>
    /// The adapted view of a recipe already evaluated for the party
    /// (<see cref="RecipeEvaluation"/>), with amounts scaled by <paramref name="portionFactor"/>;
    /// null when nothing changes or the recipe is Red (a load-bearing ingredient has no
    /// substitute: that is another dish, not an adaptation).
    /// </summary>
    public static AdaptedRecipe? For(RecipeDetail recipe, double portionFactor = 1.0)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        if (recipe.Verdict == Domain.Verdict.Red)
        {
            return null;
        }

        var swaps = SwapsOf(recipe.Flags);
        if (swaps.Count == 0)
        {
            return null;
        }

        var lines = new List<AdaptedLine>();
        for (var i = 0; i < recipe.Ingredients.Count; i++)
        {
            if (AdaptLine(i, recipe.Ingredients[i], swaps, portionFactor) is { } line)
            {
                lines.Add(line);
            }
        }

        if (lines.Count == 0)
        {
            // No line could be linked to its substitute: the steps alone would be a half view.
            return null;
        }

        var used = swaps
            .Where(s => lines.Any(l => l.Original == s.Original))
            .Select(s => s with { InUnit = UnitOfLines(recipe, lines, s) })
            .ToList();
        var steps = recipe.Instructions.Select(step => Mark(step, used)).ToList();
        return new AdaptedRecipe(lines, steps, used);
    }

    /// <summary>
    /// Splits <paramref name="text"/> at every whole-word occurrence of an original's name.
    /// Whole words only ("Sahne", never inside "Sahnesauce"; a piece of the food counts:
    /// "Knoblauchzehe"), case-insensitive; when names overlap the longer one wins ("Saure Sahne"
    /// before "Sahne").
    /// </summary>
    public static IReadOnlyList<AdaptedSegment> Mark(string text, IReadOnlyList<AdaptedSwap> swaps)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(swaps);
        return Split(text, [.. swaps.SelectMany(s => s.Names.Select(n => (n, new AdaptedSegment("", s.Substitute, s.Ratio, s.InUnit))))]);
    }

    /// <summary>
    /// Splits <paramref name="text"/> at every whole-word occurrence of a name; the piece takes
    /// the name's segment with the text as written. Longer names win where names overlap.
    /// </summary>
    private static List<AdaptedSegment> Split(string text, IReadOnlyList<(string Name, AdaptedSegment Mark)> marks, bool inflected = false)
    {
        var names = marks.OrderByDescending(n => n.Name.Length).ToList();
        var segments = new List<AdaptedSegment>();
        var plainStart = 0;
        var pos = 0;
        while (pos < text.Length)
        {
            var (length, mark) = names
                .Select(n => (Length: WordLengthAt(text, pos, n.Name, inflected), n.Mark))
                .FirstOrDefault(n => n.Length > 0);
            if (mark is null)
            {
                pos++;
                continue;
            }

            if (pos > plainStart)
            {
                segments.Add(new AdaptedSegment(text[plainStart..pos]));
            }

            segments.Add(mark with { Text = text.Substring(pos, length) });
            pos += length;
            plainStart = pos;
        }

        if (plainStart < text.Length || segments.Count == 0)
        {
            segments.Add(new AdaptedSegment(text[plainStart..]));
        }

        return segments;
    }

    /// <summary>
    /// A step (or a piece of one) of the adapted view: the originals of <paramref name="adapted"/>
    /// get their substitute, and every whole-word name in <paramref name="leftOut"/> is marked as
    /// left out, so the steps do not ask for an ingredient the list no longer has.
    /// </summary>
    /// <remarks>
    /// With <paramref name="kept"/> (the names of the recipe's other lines) the left-out
    /// ingredients are first taken out of the step where that reads cleanly
    /// (<see cref="StepLeaveOut"/>); only the mentions that must stay are marked.
    /// </remarks>
    public static IReadOnlyList<AdaptedSegment> MarkStep(string text, AdaptedRecipe? adapted, IReadOnlyList<string> leftOut, IReadOnlyList<string>? kept = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(leftOut);
        if (kept is not null)
        {
            var alone = FoodsAlone(leftOut, kept);
            leftOut = [.. leftOut, .. alone];
            text = StepLeaveOut.Clean(text, leftOut, kept, alone);
        }

        var segments = adapted?.MarkStep(text) ?? [new AdaptedSegment(text)];
        if (leftOut.Count == 0)
        {
            return segments;
        }

        // Left-out names are looked for only in the plain text, never inside a substitute's original.
        var marks = leftOut.Select(n => (n, new AdaptedSegment("", LeftOut: true))).ToList();
        // A step says "Tomaten" where the list said "Tomate": plural and case endings count too.
        return [.. segments.SelectMany(part => part.Substitute is null ? Split(part.Text, marks, inflected: true) : [part])];
    }

    /// <summary>
    /// The food alone where a left-out name says a piece or a colour of it: a step
    /// says "Knoblauch" where the list said "Knoblauchzehen", "Oliven" where it said "Schwarze Oliven".
    /// Not when the step could mean a kept line (<paramref name="kept"/> may hold every line,
    /// <see cref="CouldMean"/>).
    /// </summary>
    private static IReadOnlyList<string> FoodsAlone(IReadOnlyList<string> leftOut, IReadOnlyList<string> kept)
    {
        var others = kept.Where(k => !leftOut.Any(n => k.Contains(n, StringComparison.OrdinalIgnoreCase))).ToList();
        return [.. leftOut
            .Select(FoodAlone).OfType<string>()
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
        var stems = Endings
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
    private static string? FoodAlone(string name)
    {
        var space = name.IndexOf(' ', StringComparison.Ordinal);
        var piece = PieceWords.Where(p => name.EndsWith(p, StringComparison.OrdinalIgnoreCase)).MaxBy(p => p.Length);
        var food = space > 0 && Colours.Contains(name[..space], StringComparer.OrdinalIgnoreCase)
            ? name[(space + 1)..]
            : name[..^(piece?.Length ?? name.Length)].Trim();
        return food is { Length: > 3 }
            && !IsGeneral(food[(food.LastIndexOf(' ') + 1)..])
            && !Stocks.Any(s => food.EndsWith(s, StringComparison.OrdinalIgnoreCase))
                ? food
                : null;
    }

    /// <summary>One of <see cref="GeneralWords"/>, also with an ending ("Schokoladen|stücke").</summary>
    private static bool IsGeneral(string word) =>
        GeneralWords.Any(g => word.StartsWith(g, StringComparison.OrdinalIgnoreCase) && Endings.Contains(word[g.Length..], StringComparer.OrdinalIgnoreCase));

    /// <summary>The names an ingredient goes by in a recipe's text: canonical and shown name, without a bracket.</summary>
    public static IReadOnlyList<string> NamesOf(FlaggedIngredientDto flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return [.. new[] { flag.CanonicalName, flag.DisplayName }
            .OfType<string>()
            .Select(Core)
            .Where(n => n.Length > 1)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// The names every line of the recipe goes by (canonical and what to buy), so a step can
    /// tell a sentence about left-out lines only (<see cref="StepLeaveOut"/>).
    /// </summary>
    public static IReadOnlyList<string> LineNames(RecipeDetail recipe)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        return [.. recipe.Ingredients
            .SelectMany(l => new[] { l.CanonicalName, l.Item })
            .OfType<string>()
            .Where(n => n.Length > 1)
            .Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>
    /// The swaps of this recipe's own flags. One carried from the household's own recipe names a line
    /// of that recipe, where its swap belongs (ADR 0073); here it would replace the homemade line or
    /// one that only shares the name.
    /// </summary>
    private static List<AdaptedSwap> SwapsOf(IReadOnlyList<FlaggedIngredientDto> flags) =>
        [.. flags
            .Where(f => f.Via is null && f.SuggestedSubstitution is { LabelCheck: false, ToDisplay.Length: > 0 })
            .Select(f => new AdaptedSwap(
                Core(f.DisplayName),
                Core(f.SuggestedSubstitution!.ToDisplay),
                NamesOf(f),
                f.SuggestedSubstitution.Ratio is > 0 and var r ? r : 1.0,
                f.SuggestedSubstitution.Units,
                Icon: f.SuggestedSubstitution.Icon))
            .Where(s => s.Names.Count > 0)];

    private static AdaptedLine? AdaptLine(int index, RecipeIngredientDto line, List<AdaptedSwap> swaps, double factor)
    {
        var swap = swaps.FirstOrDefault(s => s.Names.Any(n => Same(n, line.CanonicalName)));
        if (swap is null)
        {
            return null;
        }

        var measure = swap.MeasureFor(line.Unit, line.Amount);
        if (measure.ChangesUnit)
        {
            // The substitute has its own unit ("6 Blatt Gelatine" → "¾ TL Agar-Agar"): the
            // written amount and unit cannot stay, so the line is rebuilt from the stored ones.
            return new AdaptedLine(index, Fallback(line with { Unit = measure.Unit }, swap, factor * measure.Ratio), swap.Original, swap.Icon);
        }

        var scaled = Portions.ScaleLine(line.RawText, line.Amount, line.Unit, factor * swap.Ratio);
        var segments = Mark(scaled, [swap]);
        if (segments.All(s => s.Substitute is null))
        {
            // The line names the original differently ("1 Becher Rahm"): keep the scaled
            // amount and unit, put the substitute in place of the rest.
            segments = Fallback(line, swap, factor * swap.Ratio);
        }

        return new AdaptedLine(index, segments, swap.Original, swap.Icon);
    }

    /// <summary>The unit change the recipe's lines used for <paramref name="swap"/>, or null.</summary>
    private static UnitSwapDto? UnitOfLines(RecipeDetail recipe, List<AdaptedLine> lines, AdaptedSwap swap) =>
        lines
            .Where(l => l.Original == swap.Original)
            .Select(l => recipe.Ingredients[l.Index])
            .Select(l => swap.MeasureFor(l.Unit, l.Amount).Swap)
            .FirstOrDefault(u => u is not null);

    /// <summary>Amount (× <paramref name="factor"/>, the portions and the substitute's ratio) and unit, then the substitute.</summary>
    private static List<AdaptedSegment> Fallback(RecipeIngredientDto line, AdaptedSwap swap, double factor)
    {
        var amount = line.Amount is > 0 and var a
            ? Portions.FormatAmount(a * factor, line.Unit)
            : null;
        var prefix = string.Join(' ', new[] { amount, line.Unit }.Where(p => !string.IsNullOrWhiteSpace(p)));
        return prefix.Length == 0
            ? [new AdaptedSegment(swap.Original, swap.Substitute)]
            : [new AdaptedSegment(prefix + " "), new AdaptedSegment(swap.Original, swap.Substitute)];
    }

    /// <summary>
    /// German plural and case endings a step may add to a name ("Tomate" → "Tomaten", "Pilz" → "Pilze").
    /// Names of three letters or fewer stay exact, so "Ei" never matches "Ein".
    /// </summary>
    private static readonly string[] Endings = ["", "n", "en", "e", "s", "es", "er"];

    /// <summary>
    /// Words for a cut or a piece of the food itself ("Knoblauch|zehe", "Tomaten|würfel",
    /// "Zwiebel|ringe"), so a step that names the food by its piece still means that line.
    /// Deliberately a short list of forms instead of any longer word: a compound otherwise names
    /// another thing as often as the food ("Knoblauchpresse", "Pfefferminze", "Zuckererbsen",
    /// "Tomatenmark", "Sahnesauce"), and marking those would tell a household to swap or leave out
    /// something the recipe never listed. Processed forms ("pulver", "mark", "saft", "paste") are
    /// other products and stay out.
    /// </summary>
    private static readonly string[] PieceWords =
    [
        "zehe", "zehen", "knolle", "knollen", "würfel", "würfeln", "scheibe", "scheiben", "stück", "stücke", "stücken",
        "streifen", "ring", "ringe", "ringen", "hälfte", "hälften", "spalte", "spalten", "schnitz", "schnitze",
        "blatt", "blätter", "blättchen", "zweig", "zweige", "stange", "stangen", "stängel", "röschen",
    ];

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

    /// <summary>Linking letters between the food and a piece word ("Tomate|n|würfel", "Knoblauch||zehe").</summary>
    private static readonly string[] Links = ["", "n", "en", "s", "es"];

    /// <summary>
    /// Length of the whole word <paramref name="word"/> at <paramref name="pos"/> (with an ending
    /// when <paramref name="inflected"/>, or followed by a piece word of <see cref="PieceWords"/>), or 0.
    /// </summary>
    internal static int WordLengthAt(string text, int pos, string word, bool inflected)
    {
        if (!StartsWordAt(text, pos, word))
        {
            return 0;
        }

        var end = pos + word.Length;
        foreach (var ending in inflected && word.Length > 3 ? Endings : [""])
        {
            if (WordEndsAfter(text, end, ending))
            {
                return word.Length + ending.Length;
            }
        }

        var piece = word.Length > 3 ? PieceLengthAt(text, end) : 0;
        return piece > 0 ? word.Length + piece : 0;
    }

    /// <summary>Length of a link plus a piece word that ends the word at <paramref name="pos"/>, or 0.</summary>
    private static int PieceLengthAt(string text, int pos)
    {
        foreach (var link in Links)
        {
            foreach (var piece in PieceWords)
            {
                var tail = link + piece;
                if (WordEndsAfter(text, pos, tail))
                {
                    return tail.Length;
                }
            }
        }

        return 0;
    }

    /// <summary>True when <paramref name="tail"/> stands at <paramref name="pos"/> and the word ends right after it.</summary>
    private static bool WordEndsAfter(string text, int pos, string tail)
    {
        var stop = pos + tail.Length;
        return stop <= text.Length
            && string.Compare(text, pos, tail, 0, tail.Length, StringComparison.OrdinalIgnoreCase) == 0
            && (stop == text.Length || !char.IsLetterOrDigit(text[stop]));
    }

    private static bool StartsWordAt(string text, int pos, string word) =>
        pos + word.Length <= text.Length
        && string.Compare(text, pos, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0
        && (pos == 0 || !char.IsLetterOrDigit(text[pos - 1]));

    private static bool Same(string a, string b) =>
        string.Equals(Core(a), Core(b), StringComparison.OrdinalIgnoreCase);

    /// <summary>"Pflanzenöl (z. B. Rapsöl)" → "Pflanzenöl".</summary>
    private static string Core(string name)
    {
        var bracket = name.IndexOf('(', StringComparison.Ordinal);
        return (bracket >= 0 ? name[..bracket] : name).Trim();
    }
}
