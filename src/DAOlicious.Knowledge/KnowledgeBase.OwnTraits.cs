using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>What a swap from <c>traits.json</c> leaves of the traits in a line that names more than one food.</summary>
public sealed partial class KnowledgeBase
{
    /// <summary>Traits with a rule of their own for the rest of the line (grain, nickel, pollen).</summary>
    private const FoodTraits SettledElsewhere = GrainTraits | FoodTraits.Nickel | PollenKinds.All;

    /// <summary>
    /// A swap replaces one food of the line, and another one keeps what it brings or may bring: coconut aminos for
    /// the soy sauce of "Sojasauce mit Tofu" leave the soy of the tofu. A food that takes the same swap is replaced
    /// with it, and so is one that names the same food ("Käse, Gouda"). Null when nothing is left that the swap
    /// settles. The lactose stays settled as for the curated swaps (<see cref="SettlingOnlyItsFood"/>).
    /// </summary>
    private Substitution? LeavingOtherTraits(Substitution swap, TraitEntry source, List<LineFood> foods, TraitMatch match, string canonicalName, string line)
    {
        if (swap.Fixes is not { } fixes || (fixes.Traits & ~SettledElsewhere) == FoodTraits.None)
        {
            return swap;
        }

        List<LineFood> inName = [.. (foods.Count > 0 ? foods : [new LineFood(canonicalName, canonicalName)]).SelectMany(AtPlaceWords)];
        foods = [.. inName, .. FoodsLeftOutOfName(source, inName, line)];

        if (foods.Count < 2)
        {
            return swap;
        }

        bool TakesTheSwap(LineFood food)
        {
            return traits.Match(food.Name).HeadEntries.Any(e => e.Key == source.Key
                    || FamilyOf(e) == FamilyOf(source)
                    || e.Alternatives.Any(a => a.ToDisplay == swap.ToDisplay))
                // "blätterteig mit butter" is one entry for the whole pastry.
                || (source.Key.Contains(" mit ", StringComparison.Ordinal)
                    && source.Key.Split(' ').Contains(TraitMatcher.Fold(food.Name)));
        }

        foods = WithKindsBehindColon(foods);
        var replaced = foods.FindAll(TakesTheSwap);
        if (replaced.Count == 0)
        {
            // "käsesauce und sojasauce-sauce": only as part of the line is the cheese a food to swap, not in its sauce alone.
            replaced = foods.FindAll(f => traits.Match(f.Name).Entries.Any(e => e.Key == source.Key));
        }

        // "Rindfleisch, Rinderfilet und Rinderhüfte": the hip belongs to the fillet through the meat in front of both.
        while (foods.Find(f => !replaced.Contains(f) && replaced.Exists(r => IsSameFoodInList(f, r, foods, line))) is { } same)
        {
            replaced.Add(same);
        }

        var rest = foods
            .Where(f => !replaced.Contains(f))
            .Aggregate(FoodTraits.None, (all, f) => all | LeftIn(f, match, line));
        var left = fixes with { Traits = fixes.Traits & ~(rest & ~SettledElsewhere) };
        return left.Histamine || left.Lactose || left.Traits != FoodTraits.None ? swap with { Fixes = left } : null;
    }

    /// <summary>
    /// "500 g Hackfleisch, 2 EL Schmalz" and "Schinken (mit Leber gefüllt)": the name keeps one food only, but the swap for either
    /// leaves the other in the dish. The fat a food is fried in goes with the food, so only a swap for the fat itself lists it.
    /// </summary>
    private List<LineFood> FoodsLeftOutOfName(TraitEntry source, List<LineFood> inName, string line)
    {
        var named = inName.SelectMany(f => traits.Match(f.Name).Entries).Select(e => e.Key).ToHashSet(StringComparer.Ordinal);
        var found = new List<LineFood>();
        line = PartsNotInTheDish().Replace(line, string.Empty);
        foreach (var part in WrittenParts(line))
        {
            var entries = traits.Match(part).Entries;
            var isNew = entries.Any(e => !named.Contains(e.Key));
            var isTheFat = entries.All(e => FatWord().IsMatch(e.Key)) && entries.All(e => e.Key != source.Key);
            if (isNew && !isTheFat && !(OnlyNamesAnimal(part, ofMeat: false) && BringsNoFoodOfItsOwn(part, line)))
            {
                found.Add(new LineFood(part, part));
            }
        }

        return found;
    }

    /// <summary>"Rehrücken - Schmalz" and "Rindsleber auf Schinken" are one name to the parser and two foods to a swap.</summary>
    private static IEnumerable<LineFood> AtPlaceWords(LineFood food) =>
        PlaceWords().Split(food.Name) is { Length: > 1 } parts ? parts.Where(p => p.Length > 0).Select(p => new LineFood(p, p)) : [food];

    [GeneratedRegex(@"\s+(?:[-–—]|auf|an|unter|neben)\s+|\s*[;\[\]]\s*", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PlaceWords();

    /// <summary>The line cut at everything that may put a second food next to the first.</summary>
    private IEnumerable<string> WrittenParts(string line) =>
        line.Split([',', ';', '(', ')', '[', ']', ':', '/'])
            .SelectMany(clause => BetweenFoods().Split(clause))
            .Select(FoodWordsOf)
            .Where(part => part.Length > 0);

    /// <summary>"EL Schmalz zum Anbraten" and "Leber gefüllt": from the first to the last word that names a food.</summary>
    private string FoodWordsOf(string part)
    {
        // "in Schmalz angebraten" names no roast, though "braten" ends its last word.
        var food = PreparationWords.Split(PurposeBehind().Replace(part, string.Empty)).Food;
        var words = Word().Matches(food).Select(m => m.Value).ToList();
        HashSet<string> KeysOf(IEnumerable<string> of)
        {
            return [.. traits.Match(string.Join(' ', of)).Entries.Select(e => e.Key)];
        }

        var whole = KeysOf(words);
        while (words.Count > 1 && whole.SetEquals(KeysOf(words.Skip(1))))
        {
            words.RemoveAt(0);
        }

        while (words.Count > 1 && whole.SetEquals(KeysOf(words.SkipLast(1))))
        {
            words.RemoveAt(words.Count - 1);
        }

        return whole.Count == 0 ? string.Empty : string.Join(' ', words);
    }

    /// <summary>Also "Frischkäse (Doppelrahmstufe)", "Butter (enthält Milch)", "Brot (milchfrei)" and the "z. B." that names a kind.</summary>
    [GeneratedRegex("""
        (?<!\p{L})(?:
            (?:ohne|statt|anstatt|anstelle|oder|bzw\.?|alternativ|ersatzweise|wahlweise|für|fürs|enthält|zu[mr]\s+\p{L}+\s+vo[mn])(?!\p{L})[^,;()]*
          | z\.\s?B\.\s* | zum\s+Beispiel\s* | \p{L}*stufe(?!\p{L}) | \p{L}{2,}frei(?:e[mnrs]?)?(?!\p{L}))
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex PartsNotInTheDish();

    [GeneratedRegex(@"\s[-–—]\s|\d+|[&+]|(?<!\p{L})(?:und|mit|plus|sowie|samt|nebst|inkl|inklusive|dazu|in|im|auf|an|unter|über|neben|aus|vom|von)(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex BetweenFoods();

    /// <summary>
    /// What a food of the line brings or may bring to it: nothing the line takes out of it ("Brot (milchfrei) mit
    /// Butter"), but also what the plant substitute it stands for may be made of ("Wurst (vegan)").
    /// </summary>
    private FoodTraits LeftIn(LineFood food, TraitMatch line, string text)
    {
        if (FoodNamedIn(food.Name, text) is not { } name)
        {
            return FoodTraits.None;
        }

        var load = SingleProfile(name, name == food.Name ? food.Text : name)?.ToLoad().AnyTraits ?? FoodTraits.None;
        var entries = traits.Match(name).Entries;
        var freed = entries.Aggregate(FoodTraits.None, (all, e) => InLine(e, line) is { Count: > 0 } own
            ? all | (TraitsOf(e) & ~own.Aggregate(FoodTraits.None, (left, o) => left | TraitsOf(o)))
            : all);
        // Another word of the food may still bring what the line takes out of the first one.
        var kept = entries.Aggregate(FoodTraits.None, (all, e) => all | (InLine(e, line) is { Count: > 0 } own
            ? own.Aggregate(FoodTraits.None, (left, o) => left | TraitsOf(o))
            : TraitsOf(e)));
        var plants = line.PlantMays.Where(p => entries.Any(e => e.Key == p.Entry.Key)).Aggregate(FoodTraits.None, (all, p) => all | p.May);
        var left = (load & ~(freed & ~kept)) | plants;
        return IsMilkFree(name, text) ? left & ~FoodTraits.Milk : left;
    }

    /// <summary>
    /// "Brot (milchfrei)", "milchfreies Brot". The word is only read here, where it says that the food leaves the butter next to
    /// it as the one with milk; the line itself stays rated with milk. Any word of doubt ("möglichst", "oder normales") counts.
    /// </summary>
    private static bool IsMilkFree(string food, string line) =>
        !DoubtsMilkFree().IsMatch(line)
        && MilkFreeFood().Matches(line) is { Count: > 0 } said
        && TraitMatcher.Fold(food).Split(' ') is var words
        && said.Any(m => words.Contains(TraitMatcher.Fold(m.Groups["food"].Value)));

    private static FoodTraits TraitsOf(TraitEntry entry)
    {
        var (contains, may) = PollenKinds.Normalize(TreeNutKinds.Normalize(entry.Contains, entry.MayContain));
        return contains | may;
    }

    [GeneratedRegex(@"milchfreie[mnrs]?\s+(?<food>[\p{L}-]+)|(?<food>[\p{L}-]+)\s*(?:\(\s*milchfrei\s*\)|,\s*milchfrei(?=\s*(?:,|$)))", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex MilkFreeFood();

    [GeneratedRegex("""
        / | (?<!\p{L})(?:oder|bzw|beziehungsweise|alternativ|ersatzweise|wahlweise|normal\p{L}*|möglichst|moeglichst|besten|idealerweise|kann|darf|sollte
        |fast|nahezu|beinahe|quasi|wenn|falls|ggfs?|gegebenenfalls|evtl?|eventuell|optional|bei|je|gerne?|auch|lieber|nicht|keine?\p{L}*|wunsch|bedarf)(?!\p{L})
        """, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.IgnorePatternWhitespace)]
    private static partial Regex DoubtsMilkFree();

    /// <summary>
    /// The food a part of the line names once its cut or purpose is left out: the cheese of "Scheiben vom Gouda" and "als
    /// Topping Käse". Null when none remains: "in Streifen vom Rind" says of which animal the meat is, "für den Milchreis"
    /// what the milk is for.
    /// </summary>
    private static string? FoodNamedIn(string part, string line)
    {
        var name = PurposeBehind().Replace(part, string.Empty);
        if (FoodInMedium.IsCutOfTheFood(name))
        {
            name = CutInFront().Match(name) is { Success: true } cut ? name[cut.Length..] : string.Empty;
            name = Animal().IsMatch(name) ? string.Empty : name;
        }
        else if (OfferedInstead().IsMatch(name) || InsteadOfIt().IsMatch(name))
        {
            return null;
        }
        else if (PurposeInFront().IsMatch(name))
        {
            // Only the line as written tells the words that describe the purpose from its noun ("für den cremigen Milchreis").
            var at = line.IndexOf(name, StringComparison.OrdinalIgnoreCase);
            var written = at < 0 ? name : line.Substring(at, name.Length);
            var purpose = PurposeAsWritten().Match(written) is { Success: true } noun ? noun : PurposeInSmallLetters().Match(written);
            name = purpose.Success ? name[purpose.Length..] : string.Empty;
        }

        name = name.Trim(' ', ',', ':', '(', ')');
        return name.Length == 0 ? null : name;
    }

    /// <summary>"scheiben vom gouda", "stücke von parmesan"; not "scheiben ohne rinde vom brot".</summary>
    [GeneratedRegex(@"^(?:(?!ohne\s)\S+\s+)*?(?:vom|von)\s+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CutInFront();

    [GeneratedRegex(@"^(?:statt|anstatt|anstelle|oder)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InsteadOfIt();

    /// <summary>"Milch, für den Milchreis": the parser joins what the food is for with "und".</summary>
    [GeneratedRegex(@"^(?:für|fürs|zum|zur|als|nach)\s", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PurposeInFront();

    [GeneratedRegex(@"^\p{L}+\s+(?:\p{Ll}+\s+)*\p{Lu}[\p{L}-]*", RegexOptions.CultureInvariant)]
    private static partial Regex PurposeAsWritten();

    /// <summary>Behind an article a word in "-en" or "-e" in front of another one describes it.</summary>
    [GeneratedRegex(@"^\p{L}+\s+(?:(?:den|die|das|dem|der)\s+(?:\p{L}+en?\s+(?=\p{L}))?)?[\p{L}-]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PurposeInSmallLetters();

    /// <summary>"Mehl für den Hefeteig mit Milch": what the flour is for brings nothing.</summary>
    [GeneratedRegex(@"\s(?:für|fürs|zum|zur)\s.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex PurposeBehind();
}
