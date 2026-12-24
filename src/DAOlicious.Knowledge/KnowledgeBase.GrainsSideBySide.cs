using System.Collections.Frozen;
using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Lines with two foods that hold gluten next to each other ("Nudeln mit Paniermehl", "Brötchen und Bier").</summary>
public sealed partial class KnowledgeBase
{
    /// <param name="Name">The food as the line spells it.</param>
    /// <param name="Added">true = it stands behind "mit" or "gefüllt", not behind "und".</param>
    /// <param name="Filled">true = it is what the food in front is filled or topped with, so no part of its dough.</param>
    /// <param name="Apart">true = the line joins it with "plus" or weighs it, so the food in front is not made of it.</param>
    private sealed record FoodAtPlace(string Name, bool Added, bool Filled, bool Apart = false);

    /// <summary>
    /// A gluten-free swap changes one food of the line. Another one that surely holds gluten keeps its own,
    /// so the swap must not claim to settle it: gluten-free crumbs leave the pasta of "Nudeln mit
    /// Paniermehl". Null when nothing is left that the swap settles.
    /// </summary>
    private Substitution? WithGrainOfTheFoodsBeside(Substitution swap, TraitEntry source, TraitMatch line, IReadOnlyList<FoodAtPlace> foods)
    {
        // A swap for the gluten looks at every grain of the line, one for the rye ("Dinkelmehl") at rye only.
        if (foods.Count == 0 || swap.Fixes is not { } fixes || (fixes.Traits & (FoodTraits.Gluten | FoodTraits.Rye)) == FoodTraits.None)
        {
            return swap;
        }

        var isForGluten = fixes.Traits.HasFlag(FoodTraits.Gluten);
        bool HoldsIt(FoodTraits contains, FoodTraits may, IEnumerable<TraitEntry> entries)
        {
            return isForGluten
                ? contains.HasFlag(FoodTraits.Gluten) || entries.Any(MayNeedItsOwnSwap)
                : (contains | may).HasFlag(FoodTraits.Rye);
        }

        var matches = foods.Select(f => traits.Match(f.Name)).ToList();

        // -1: the food of the swap stood only in a choice, so the swap leaves every food that remains.
        var own = matches.FindIndex(m => m.HeadEntries.Any(e => e.Key == source.Key));
        var rest = FoodTraits.None;
        for (var i = 0; i < foods.Count; i++)
        {
            // "Mehl und Weizenmehl" is one swap: the second food takes the same.
            if (i == own || IsEatenWithGrain(source, foods[i].Name) || !HoldsIt(matches[i].Contains, matches[i].MayContain, matches[i].HeadEntries)
                || matches[i].HeadEntries.Any(TakesTheSameSwap)
                || IsGrainOfTheProduct(source, foods, matches, own, i))
            {
                continue;
            }

            // The line knows what a word stands for ("Mehl für Kuchen und Spätzle"), the bare food does not.
            var keys = matches[i].Entries.Select(e => e.Key).ToHashSet(StringComparer.Ordinal);
            rest = line.EntriesInLine
                .Where(e => keys.Contains(e.Key) && !TakesTheSameSwap(e) && HoldsIt(e.Contains, e.MayContain, [e]) && !BelongsTo(source, e, foods, own, i))
                .Aggregate(rest, (all, e) => all | e.Contains | e.MayContain);
        }

        rest |= StarchOfGlutenFreeFoods(line, TakesTheSameSwap);
        var left = fixes with { Traits = fixes.Traits & ~(rest & GrainTraits) };
        return left.Histamine || left.Lactose || left.Traits != FoodTraits.None ? swap with { Fixes = left } : null;

        // The line often says the word of the food again: "Nudeln (mit Ei), für Nudelauflauf".
        bool TakesTheSameSwap(TraitEntry e)
        {
            // "Tamari ohne Weizen" is bought instead of the tamari next to the soy sauce too.
            return e.Key == source.Key || e.Alternatives.Any(a => a.ToDisplay == swap.ToDisplay)
                || (MayNeedItsOwnSwap(e) && TraitMatcher.Fold(swap.ToDisplay).Split(' ')[0] == e.Key)
                || IsKindOf(e, source) || IsKindOf(source, e);
        }
    }

    /// <summary>
    /// Soba is often mixed with wheat, so it has a gluten-free swap of its own and stays a problem next to the one
    /// for the soy sauce. Baking powder, which only may hold a trace, has none.
    /// </summary>
    private static bool MayNeedItsOwnSwap(TraitEntry entry) =>
        entry.MayContain.HasFlag(FoodTraits.Gluten) && entry.Alternatives.Any(a => a.FixesTraits.HasFlag(FoodTraits.Gluten));

    /// <summary>
    /// "Nudeln, Spaghetti" and "Kekse, Butterkekse" name one food by its general word and its kind. The parser
    /// joins them with "und", so "Spaghetti und Nudeln" reads the same; one swap fits both. Not for sheets: nobody
    /// cooks gluten-free lasagne sheets in place of the noodles next to them.
    /// </summary>
    private static bool IsKindOf(TraitEntry kind, TraitEntry general)
    {
        return kind.Grain == GrainRole.None && general.Grain == GrainRole.None && !Sheets.Contains(FamilyOf(kind))
            && (kind.Key.EndsWith(general.Key, StringComparison.Ordinal)
                || (AnyPasta.Contains(general.Key) && (Pasta.Contains(FamilyOf(kind)) || PastaShapes.Contains(kind.Key)))
                || (FamilyOf(general) == "brot" && Breads.Contains(kind.Key))
                || (FamilyOf(general) == "broetchen" && Rolls.Contains(kind.Key)));
    }

    private static string FamilyOf(TraitEntry entry) => entry.AlternativesOf ?? entry.Key;

    private static readonly FrozenSet<string> AnyPasta = FrozenSet.Create(StringComparer.Ordinal, "nudel", "teigwaren", "pasta");

    private static readonly FrozenSet<string> Breads = FrozenSet.Create(
        StringComparer.Ordinal, "baguette", "toast", "ciabatta", "focaccia", "fladenbrot", "pita", "naan", "pumpernickel", "parisette");

    private static readonly FrozenSet<string> Rolls =
        FrozenSet.Create(StringComparer.Ordinal, "semmel", "schrippe", "weggli", "weggen", "buerli", "broetli", "ciabatta", "baguette");

    /// <summary>Kinds of plain pasta. Filled ones and dumplings are dishes of their own.</summary>
    private static readonly FrozenSet<string> PastaShapes = FrozenSet.Create(
        StringComparer.Ordinal, "spaghettini", "linguine", "rigatoni", "fusilli", "farfalle", "makkaroni", "maccheroni", "orecchiette",
        "conchiglie", "orzo", "tagliatelle", "pappardelle", "fettuccine", "udon", "ramen", "mie");

    /// <summary>"Nudelsauce" and "Brotgewürz" go with a grain food and hold none. Cooking water has only the gluten of its pasta.</summary>
    private static bool IsEatenWithGrain(TraitEntry source, string name) =>
        WithGrain().IsMatch(name)
            || (CookingWater().IsMatch(name) && (Pasta.Contains(FamilyOf(source)) || Pasta.Contains(source.Key)));

    [GeneratedRegex(@"(?:nudel|spaghetti|pasta|brot|brötchen)\p{L}*(?:sauce|soße|sosse|gewürz|aufstrich|belag)n?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WithGrain();

    [GeneratedRegex(@"\p{L}{3}wasser$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CookingWater();

    /// <summary>
    /// "Nudeln mit Hartweizengrieß", "Sojasauce (mit Weizen)": the grain the product is made of goes with
    /// it. Crumbs and finished foods stay foods of their own, and so does what comes on top ("mit Dinkelmehl
    /// bestäubt", "mit 50 g Weizenmehl") and plain "Mehl", which names no grain of the product.
    /// </summary>
    private bool IsGrainOfTheProduct(
        TraitEntry source, IReadOnlyList<FoodAtPlace> foods, List<TraitMatch> matches, int own, int other)
    {
        var family = FamilyOf(source);
        var isPasta = Pasta.Contains(family) || Dumplings.Contains(family);
        var isBaked = source.Grain == GrainRole.None && !isPasta && !CookedGrains.Contains(family) && !SaucesAndDrinks.Contains(family);
        return own >= 0 && own < other && !foods[other].Apart && !IsFoodMadeOfGrain(foods, own, other) && !source.Bake && source.Grain is GrainRole.None or GrainRole.Flour
            && foods.Skip(own + 1).Take(other - own).Any(f => f.Added)
            && Enumerable.Range(own + 1, other - own).All(i => !foods[i].Filled && (IsInBetween(i) || IsGrain(i)));

        // "Brot mit Nüssen und Dinkelmehl": a food without gluten may stand between the product and its grain.
        bool IsInBetween(int i)
        {
            return DoughIngredient().IsMatch(foods[i].Name)
                || (isBaked && foods[i].Name.EndsWith("sauerteig", StringComparison.OrdinalIgnoreCase))
                || (i < other && source.Grain == GrainRole.None && !(matches[i].Contains | matches[i].MayContain).HasFlag(FoodTraits.Gluten));
        }

        bool IsGrain(int i)
        {
            // Behind a topping only a grain nobody serves next to the product still tells what it is made of.
            var isBehindTopping = Enumerable.Range(own + 1, i - own - 1)
                .Any(b => !matches[b].Contains.HasFlag(FoodTraits.Gluten) && !DoughIngredient().IsMatch(foods[b].Name));
            var grains = matches[i].Entries.Where(e => e.Contains.HasFlag(FoodTraits.Gluten)).ToList();
            return grains.Count > 0 && !ComesOnTop().IsMatch(foods[i].Name)
                && (CookedGrains.Contains(family)
                    ? grains.TrueForAll(e => WheatOfCookedGrains.Contains(e.Key))
                    : ((source.Grain == GrainRole.None && !isPasta) || !Kernels().IsMatch(foods[i].Name))
                        && (!isBehindTopping || CanStandBehindTopping(grains))
                        && grains.TrueForAll(IsGrainOfDough));
        }

        // Another flour, semolina or whole grain next to flour is a food of its own ("Mehl mit Grünkern").
        bool IsGrainOfDough(TraitEntry e)
        {
            return e.Grain == GrainRole.Cereal
                || (source.Grain == GrainRole.None
                    && (e.Key == "griess" || (e.Grain == GrainRole.Flour && !IsCrumbs(e)) || (e.Grain == GrainRole.Whole && !isPasta)));
        }

        bool CanStandBehindTopping(List<TraitEntry> grains)
        {
            return isBaked
                ? grains.TrueForAll(e => e.Grain != GrainRole.Whole)
                : grains.TrueForAll(e => isPasta ? WheatOfCookedGrains.Contains(e.Key) : e.Grain == GrainRole.Cereal);
        }
    }

    /// <summary>Wheat that is cooked as it is; any grain but the wheat it is made of is another food.</summary>
    private static readonly FrozenSet<string> CookedGrains = FrozenSet.Create(StringComparer.Ordinal, "couscous", "bulgur", "griess");

    private static readonly FrozenSet<string> WheatOfCookedGrains =
        FrozenSet.Create(StringComparer.Ordinal, "weizen", "hartweizen", "griess");

    /// <summary>Made of grain but not baked, so flour next to them goes into the dish ("Sojasauce mit Honig und Mehl").</summary>
    private static readonly FrozenSet<string> SaucesAndDrinks =
        FrozenSet.Create(StringComparer.Ordinal, "sojasauce", "sojasosse", "ponzu", "bier", "hafermilch");

    /// <summary>Flakes and kernels are baked into a bread, but stand next to pasta and flour.</summary>
    [GeneratedRegex("flocken|körn", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Kernels();

    /// <summary>Nobody makes pasta of a grain that is mostly cooked whole, so "Nudeln mit Grünkern" are two foods.</summary>
    private static readonly FrozenSet<string> Pasta =
        FrozenSet.Create(
            StringComparer.Ordinal, "nudel", "sobanudel", "teigwaren", "pasta", "spaghetti", "penne", "fusilli", "tagliatelle", "orzo",
            "lasagneblatt", "cannelloni");

    /// <summary>Pasta that is laid or filled, no kind of "Nudeln".</summary>
    private static readonly FrozenSet<string> Sheets = FrozenSet.Create(StringComparer.Ordinal, "lasagneblatt", "lasagne", "cannelloni");

    /// <summary>Cooked like pasta, so whole grain next to them is a food of its own too ("Gnocchi mit Gerste").</summary>
    private static readonly FrozenSet<string> Dumplings =
        FrozenSet.Create(StringComparer.Ordinal, "gnocchi", "spaetzle", "tortellini", "tortelloni", "ravioli", "maultasche");

    private static bool IsCrumbs(TraitEntry entry) =>
        entry.Grain == GrainRole.Flour && (entry.AlternativesOf == "paniermehl" || CrumbWord().IsMatch(entry.Key));

    [GeneratedRegex("paniermehl|weckmehl|panko|broe?sel|broe?smeli|brosmen", RegexOptions.CultureInvariant)]
    private static partial Regex CrumbWord();

    [GeneratedRegex(@"^(?:ei(?:ern)?|eigelb|salz|wasser|hefe|milch|malz|backpulver|natron|zucker|sesam|natursauerteig|\p{L}*(?:(?<!grün)kerne?n?|samen|nüssen?)|(?:oliven)?öl)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex DoughIngredient();

    [GeneratedRegex(@"(?<!\p{L})(?:mehl(?!\p{L})|bestäub|bestreu|bemehl|gemischt|vermisch|vermeng|gewendet|gewälzt|gebunden)|\d\s*(?:g|kg|ml|dl|el|tl|tassen?|prisen?)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex ComesOnTop();

    /// <summary>Whether the word is no second food with gluten but says something of the one that is swapped.</summary>
    private static bool BelongsTo(TraitEntry source, TraitEntry word, IReadOnlyList<FoodAtPlace> foods, int own, int other)
    {
        if (word.Grain.HasFlag(GrainRole.Purpose))
        {
            return true;
        }

        if (own < 0)
        {
            return false;
        }

        var (first, last) = (Math.Min(own, other), Math.Max(own, other));
        var hasAdded = foods.Skip(first + 1).Take(last - first).Any(f => f.Added);
        return source switch
        {
            // What is added to a bake or a breading is told apart there (FixesOwnPart).
            { Coating: true } => hasAdded || (other < own && word.Grain.HasFlag(GrainRole.Breading)),
            { Bake: true } => hasAdded && own < other,
            { Grain: GrainRole.Flour } => hasAdded && word.Coating,
            _ => false,
        };
    }

    /// <summary>"Nudeln, mit Ei, wahlweise Paniermehl": the parser joins the choice with "und".</summary>
    [GeneratedRegex(@"^(?:wahlweise|ersatzweise|alternativ|notfalls)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex OfferedInstead();

    /// <summary>
    /// What the food is made into, behind a comma: "Mehl, mit Hefe, Pizzateig", "Brötchen eingeweicht, Semmelknödel
    /// formen". A sourdough goes into the dough and brings flour of its own.
    /// </summary>
    [GeneratedRegex("""
        (?<=[,;(]\s*)(?:(?!(?:mit|und|plus|sowie)\s)(?-i:\p{Ll})\p{L}*\s+){0,3}(?-i:\p{Lu})\p{L}+
        (?:\s+(?:her|zu)?(?:stellen|bereiten|formen|kneten|machen|backen|(?:aus)?rollen)(?!\p{L})|(?<=teig)(?<!sauerteig)(?=\s*(?:[,;)]|$)))
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex MadeIntoIt();

    /// <summary>
    /// The parser leaves "(mit Paniermehl)" and ", gefüllt mit Couscous" out of the name, so a name that is one
    /// food is read again from the line. What stands there only as a choice, an example, a tool or as what the
    /// food is made into is no further food. None for a line with one food.
    /// </summary>
    private IReadOnlyList<FoodAtPlace> FoodsBeside(string canonicalName, string? rawText)
    {
        var foods = FoodsAtTheirPlace(canonicalName);
        if (rawText is null)
        {
            return foods.Count >= 2 ? foods : [];
        }

        if (foods.Count >= 2)
        {
            var made = MadeIntoIt().Matches(rawText).Select(m => m.Value).ToList();
            return [.. foods.Where(f => !OfferedInstead().IsMatch(f.Name) && !made.Exists(m => m.Contains(f.Name, StringComparison.OrdinalIgnoreCase)))
                .Select(f => WithItsGrain(f, rawText))
                .Select(f => IsFoodOfItsOwn(f.Name, rawText) ? f with { Added = false, Apart = true } : f)];
        }

        var line = JoinedAside().Replace(MadeIntoIt().Replace(rawText, string.Empty), " und ");
        if (line == rawText && !SideBySide().IsMatch(line))
        {
            return [];
        }

        // One food is enough when a choice was cut: "Nudeln (nicht mit Paniermehl)" needs no other crumbs.
        var rest = WithoutWhatIsNoFood(line);
        foods = FoodsAtTheirPlace(rest);
        return foods.Count >= 2 || rest.Length < line.Length ? foods : [];
    }

    /// <summary>
    /// "Brot ohne Hefe plus 100 g Gerste": the parser writes "mit" for the "plus" and drops the amount, but no
    /// bread is made of a grain that is weighed next to it.
    /// </summary>
    private static bool IsFoodOfItsOwn(string name, string rawText) =>
        JoinedBehind().Matches(rawText).Any(m => m.Groups["food"].Value.Contains(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>What "plus" adds, with any amount and pack in front ("plus 1 Dose Gerste"), up to the next word that joins.</summary>
    [GeneratedRegex(@"(?:(?<!\p{L})(?:plus|sowie|dazu)\s+|\+\s*)(?<food>(?:(?!(?<!\p{L})(?:und|mit|ohne|in|aus|für|von|vom|plus|sowie|oder)(?!\p{L}))[^,;+])+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinedBehind();

    /// <summary>"Nudeln (und Paniermehl)", "Nudeln plus Paniermehl"</summary>
    [GeneratedRegex(@"\s*[,(]\s*(?:und|&)\s+|(?:\s*[,(]\s*|\s+)(?:(?:plus|sowie|dazu)\s+|\+\s*)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex JoinedAside();

    // "etwa" and "wie" open an example only in front of a noun ("wie Spaghetti"), not in "etwa 50 g" or "wie gewohnt".
    // Examples may be a list, so they go on behind a comma until "mit" or "und" adds a food.
    [GeneratedRegex("""
        (?<!\p{L})(?:
            (?:oder|bzw|beziehungsweise|alternativ|wahlweise|ersatzweise|notfalls|(?:an)?statt|anstelle|nicht\s+mit)(?!\p{L})(?:(?!\sund\s)[^,;()])*
          | (?:am\s+besten|idealerweise|vorzugsweise|bevorzugt)(?!\p{L})(?:(?!\s(?:mit|und)\s)[^,;()])*
          | (?:z\.\s?B|zum\sBeispiel|beispielsweise|(?:wie|etwa)(?=\s+(?-i:\p{Lu})))(?!\p{L})(?:(?!,\s*(?:mit|und|gefüllt|belegt)\s)[^;()])*
          | (?:für|fürs|nach|laut|gemäß|als|aus|vom)\s+(?:(?!(?:mit|und)\s)\p{L}+\s+){0,2}?(?-i:\p{Lu})\p{L}+
          | in\s+(?:(?-i:\p{Ll})\p{L}*\s+){0,2}\p{L}+\s+(?:ge|zer)(?:schnitten|teilt|rissen|zupft|brochen|legt|formt|rollt)(?!\p{L})
          | (?:mit|auf|in|im|am|ins|aufs)\s+(?:(?:der|dem|den|einem|einer)\s+|Hilfe\s+)?(?:(?!(?:mit|und|auf|in|im|am|ins|aufs)\s)(?-i:\p{Ll})\p{L}*\s+){0,2}?
            \p{L}*(?:messer|holz|hölzer|maschine|schneider|schere|säge|form|blech|ausstecher|reibe|mühle|pinsel|hobel|brett|sieb|presse|gabel|eisen|toaster|röster|automat|automate|ofen|topf|korb|kasten|schüssel|pfanne|roller|walze)n?(?!\p{L})
          | \p{L}*toaste(?:t\p{L}*|n)(?!\p{L})
          | zu[mr]?\s+(?:(?!mit\s|und\s)\p{L}+e[mnr]\s+){0,2}(?!(?:mit|und)\s)\p{L}+
        )
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex NoFurtherFood();

    private IReadOnlyList<FoodAtPlace> FoodsAtTheirPlace(string name) =>
        IsKnownWhole(name)
            ? []
            : [.. (JoinedFoods.Parts(name) is { Count: > 0 } parts ? parts : [name])
                .SelectMany(SplitAtItsWords)];

    private static IEnumerable<FoodAtPlace> SplitAtItsWords(string part)
    {
        var words = SideBySide().Matches(part);
        var filled = false;
        foreach (var (i, food) in SideBySide().Split(part).Select(f => f.Trim(' ', ',', '(', ')')).Index())
        {
            // "gefüllt mit" are two words with nothing between them.
            filled |= i > 0 && FillingVerb().IsMatch(words[i - 1].Value);
            if (food.Length > 0)
            {
                yield return new FoodAtPlace(food, Added: i > 0, filled);
                filled = false;
            }
        }
    }

    [GeneratedRegex("gefüllt|belegt|umwickelt|gespickt", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex FillingVerb();
}
