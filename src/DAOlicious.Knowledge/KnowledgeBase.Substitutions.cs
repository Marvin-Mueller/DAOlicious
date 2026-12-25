using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>Substitutes for an ingredient line: curated, inherited from the head of the name, and from the trait entries.</summary>
public sealed partial class KnowledgeBase
{
    /// <inheritdoc />
    public Substitution? Find(string canonicalName, CookingContext context) =>
        FindAll(canonicalName, string.Empty, context) is [var first, ..] ? first : null;

    /// <summary>
    /// Candidates in order of preference: in "X mit Y" those of X first (<see cref="BehindHead"/>),
    /// then best quality, then the exact cooking context, the automatic "check label" candidate last among
    /// equals. Duplicates (same display) are dropped.
    /// </summary>
    public IReadOnlyList<Substitution> FindAll(string canonicalName, string rawText, CookingContext context)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return From(canonicalName, SettlingEveryReading(canonicalName, ReadingsOf(canonicalName, rawText), context));
    }

    private static IReadOnlyList<Substitution> From(string canonicalName, IReadOnlyList<Substitution> swaps) =>
        swaps.All(s => s.FromCanonical == canonicalName) ? swaps : [.. swaps.Select(s => s with { FromCanonical = canonicalName })];

    /// <param name="alone">
    /// The name is one food of a longer line: only its own swaps count, not what stands beside it. Looking there would list
    /// the same food again and never end.
    /// </param>
    private IReadOnlyList<Substitution> SingleSubstitutions(string canonicalName, string rawText, CookingContext context, bool alone = false)
    {
        var name = additives.Resolve(canonicalName);
        return name == canonicalName
            ? KeepingHistamineInName(FindAllOf(canonicalName, rawText, context, alone), canonicalName, context)
            : [.. FindAllOf(name, rawText, context, alone).Select(s => s with { FromCanonical = canonicalName })];
    }

    private IReadOnlyList<Substitution> FindAllOf(string canonicalName, string rawText, CookingContext context, bool alone)
    {
        var foods = FoodsInMedium(canonicalName, rawText);
        var match = WithFoodsInMedium(WithNamedOil(traits.Match(TraitNameOf(canonicalName, rawText), rawText ?? string.Empty), rawText), foods);

        var line = string.IsNullOrWhiteSpace(rawText) ? canonicalName : rawText;
        var sideBySide = SplitPowders(foods.Count > 1 ? SplitFurther(foods) : FoodsSideBySide(canonicalName));

        var beside = foods.Count < 2 ? FoodsBeside(canonicalName, rawText) : [];
        var withDairy = alone ? sideBySide : WithDairyBeside(sideBySide, canonicalName, line);

        // Only alternatives of the ingredient itself: "Haferdrink" gets none of the oat entry's.
        var fromTraits = match.HeadEntries
            .SelectMany(e => e.Alternatives, (e, a) => (Entry: e, Swap: LeavingOtherNickel(e, FixesOwnPart(e, LeavingOtherLactose(e, a, match), match), match, line)))
            .Where(x => !IsFreedInLine(x.Entry, x.Swap, match) && !IsGrainOfADish(x.Entry, canonicalName, line) && !LeavesGlutenBesideOats(x.Entry, x.Swap, match, canonicalName, line)
                && (x.Swap.Context == context || x.Swap.Context == CookingContext.Any) && !IsAlreadyDone(x.Swap, match, canonicalName))
            // Before the other foods take the gluten off the swap, which tells here that it changes the grain.
            .Select(x => (x.Entry, Swap: WithNutsOfTheRest(x.Entry, WithFodmapsOfTheRest(x.Entry, ToSubstitution(x.Swap, canonicalName), match, line), match, line)))
            .Select(x => (x.Entry, Swap: foods.Count < 2 ? WithGrainOfTheFoodsBeside(x.Swap, x.Entry, match, beside) : x.Swap))
            .Select(x => (x.Entry, Swap: KeepingMarinade(x.Swap, x.Entry, match)))
            .Select(x => (x.Entry, Swap: x.Swap is null ? null : LeavingOtherTraits(x.Swap, x.Entry, withDairy, match, canonicalName, line)))
            .Select(x => (x.Entry, Swap: alone ? x.Swap : LeavingDairyOfTheName(x.Swap, x.Entry, withDairy, match, line)))
            .Select(x => WithinItsFood(x.Swap, f => traits.Match(f).HeadEntries.Any(e => e.Key == x.Entry.Key)))
            .OfType<Substitution>();

        Substitution? WithinItsFood(Substitution? swap, Func<string, bool> isItsFood)
        {
            swap = swap is null || foods.Count < 2 ? swap : SettlingOnlyItsFood(swap, foods, isItsFood);
            swap = swap is null ? null : LeavingOtherHistamine(swap, sideBySide, isItsFood);
            return swap is null ? null : KeepingOtherPollen(swap, sideBySide, isItsFood);
        }

        var labelCheck = match.MayContain == FoodTraits.None
            ? []
            : new[]
            {
                new Substitution(canonicalName, DisplayName(canonicalName), CookingContext.Any,
                    SubstitutionQuality.Equivalent, LabelCheckNote)
                {
                    Fixes = new SubstitutionFixes(false, false, match.MayContain, null),
                    LabelCheck = true,
                },
            };

        var food = FoodToSwap(canonicalName);
        var curated = Curated(food, context, rawText);
        bool IsItsFood(Substitution swap, string name)
        {
            return Curated(name, context).Any(c => c.ToDisplay == swap.ToDisplay);
        }

        if (sideBySide.Count > 1)
        {
            curated = [.. curated
                .Select(s => foods.Count < 2 ? s : SettlingOnlyItsFood(s, foods, f => IsItsFood(s, f)))
                .OfType<Substitution>()
                .Select(s => SettlingOnlyItsFood(s, sideBySide, f => IsItsFood(s, f), keepLactose: true))
                .OfType<Substitution>()
                .Select(s => KeepingOtherPollen(s, sideBySide, f => IsItsFood(s, f)))];
        }

        curated = withDairy.Count > 1 ? [.. curated.Select(s => LeavingMilkBeside(s, withDairy, f => IsItsFood(s, f))).OfType<Substitution>()] : curated;
        curated = IsLactoseFreeInLine(canonicalName, match) ? [.. curated.Select(LeavingLactose).OfType<Substitution>()] : curated;

        var own = curated
            .Where(s => !IsMeatForPlantProduct(s, match))
            .Select(s => s with { FromCanonical = canonicalName })
            .Concat(fromTraits);

        List<Substitution> candidates = [.. own
            .Select(alone ? s => s : LeavingLactoseWithoutSwap(withDairy, match, context))
            .OfType<Substitution>()
            .Concat(labelCheck)
            .DistinctBy(s => s.ToDisplay, StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => (int)s.Quality)
            .ThenBy(s => s.Context == context ? 0 : 1)
            .ThenBy(s => s.LabelCheck ? 1 : 0)];
        var behindHead = BehindHead(candidates, canonicalName, rawText, context);
        return [.. candidates.OrderBy(s => behindHead.Contains(s) ? 1 : 0)];
    }

    /// <summary>The curated swaps of a name, or else those it inherits.</summary>
    private IReadOnlyList<Substitution> Curated(string canonicalName, CookingContext context, string? rawText = null) =>
        substitutions.FindAll(canonicalName, context) is { Count: > 0 } own ? own : PickledOrInherited(canonicalName, context, rawText);

    private static Substitution ToSubstitution(TraitAlternative swap, string canonicalName) =>
        new(canonicalName, swap.ToDisplay, swap.Context, swap.Quality, swap.Note)
        {
            Fixes = new SubstitutionFixes(swap.FixesHistamine, swap.FixesLactose, swap.FixesTraits,
                swap.ToCanonical ?? SubstituteKey(swap.ToDisplay))
            {
                KeptPollen = swap.KeptPollen,
            },
            Ratio = swap.Ratio,
            Units = swap.Units ?? [],
            NotWhenDefining = swap.NotWhenDefining,
        };

    /// <summary>
    /// Word variants inherit the curated swaps of their main entry: "Magerquark" and
    /// "Naturjoghurt" (head "quark", "joghurt"), "Jogurt" (alternativesOf "joghurt"). Only from
    /// the ingredient's own name, never from the rest of the line ("Sahne oder Joghurt" gets no
    /// yoghurt swap), and only when the rest of the name is no food of its own: "Haferjoghurt"
    /// and "Sojaquark" are no dairy yoghurt or quark, while "Fruchtjoghurt" is one with fruit nobody
    /// named. The caller asks only when the ingredient
    /// has no curated swaps of its own ("Rohmilch" keeps its pasteurised milk). A flavour keeps the
    /// lactose-free version ("Bananenmilch", <see cref="HasOnlyFlavoursBesideHead"/>). A fruit passes its
    /// swaps on only to a line that means pieces of it (<see cref="MeansTheFruit"/>).
    /// </summary>
    private IEnumerable<Substitution> Inherited(string canonicalName, CookingContext context, string? rawText)
    {
        var name = traits.MatchName(canonicalName, rawText);
        var line = traits.Match(canonicalName, rawText ?? string.Empty);
        var onlyHeads = name.Entries.All(e => e.IsUnnamedFruit || name.HeadEntries.Contains(e));
        return onlyHeads || HasOnlyFlavoursBesideHead(name)
            ? name.HeadEntries
                .Where(e => (!e.Fruit || MeansTheFruit(e, canonicalName)) && !IsOnlyItsFlavour(e, canonicalName))
                .SelectMany(e => SwapKeys(e, canonicalName), (e, key) => (Entry: e, Key: key))
                .DistinctBy(x => x.Key, StringComparer.Ordinal)
                .SelectMany(x => substitutions.FindAll(x.Key, context).Where(s => !IsForFreedFood(x.Entry, s, line)))
                .Select(s => onlyHeads ? s : WithoutLactoseOnly(s, name))
                .OfType<Substitution>()
                // A compound of the fruit ("Apfelmus", "Zwetschgenkompott") is usually cooked already.
                .Where(s => !s.Cooks && !IsSameFood(s.ToDisplay, canonicalName) && !BringsBackRemoved(s, name))
                .Select(s => s with { FromCanonical = canonicalName })
            : [];
    }

    /// <summary>
    /// "Junger Gouda" is a Gouda, but no swap for itself, however the line spells it ("gouda jung",
    /// "gouda (jung)", "junger gouda gerieben"): it would also displace its own label check.
    /// Every word of the swap counts: "Forelle (tiefgekühlt)" does replace a "geräucherte Forelle".
    /// </summary>
    private static bool IsSameFood(string swap, string line) =>
        WordStems(swap).IsSubsetOf(WordStems(line));

    /// <summary>
    /// "Glutenfreie Cookies" are no swap for themselves. A line that names the swap next to the
    /// food it replaces ("Bulgur mit Quinoa") still carries the trait, so there the swap stays.
    /// </summary>
    private static bool IsAlreadyDone(TraitAlternative swap, TraitMatch line, string canonicalName) =>
        IsSameFood(swap.ToDisplay, canonicalName) && (swap.FixesTraits & line.Contains) == FoodTraits.None;

    private static HashSet<string> WordStems(string name) =>
        [.. TraitMatcher.Fold(name).Split(' ').Select(WithoutAdjectiveEnding)];

    private static string WithoutAdjectiveEnding(string word) =>
        NutritionKnowledge.AdjectiveEndings.FirstOrDefault(e =>
            word.Length > e.Length + 2 && word.EndsWith(e, StringComparison.Ordinal)) is { } ending
                ? word[..^ending.Length]
                : word;

    /// <summary>
    /// "Veganer Gouda" is no dairy cheese, so a dairy cheese is no swap for it. Only traits the
    /// swap surely has count: young Gouda, whose rennet depends on the product, still replaces a
    /// "vegetarischer Gouda".
    /// </summary>
    private bool BringsBackRemoved(Substitution swap, TraitMatch line)
    {
        var removed = line.HeadEntries.Aggregate(FoodTraits.None, (all, e) => all | e.Contains)
            & ~(line.Contains | line.MayContain);
        return (removed & traits.Match(swap.Fixes?.SubstituteKey ?? swap.ToDisplay).Contains) != FoodTraits.None;
    }

    /// <summary>"Chorizo-Gewürz", "Chorizo-Öl" and "Chorizo-Butter" are no sausage, just as "Chorizogewürz" is none.</summary>
    /// <remarks>A spice mix named after a meat has lost its meat traits by now, so the form of the entry counts too.</remarks>
    private static bool IsOnlyItsFlavour(TraitEntry meat, string canonicalName) =>
        (meat.MeatForm || meat.Contains.HasFlag(FoodTraits.Meat))
        && FlavouredProduct().Matches(canonicalName).Any(m => TraitMatcher.Fold(m.Groups["meat"].Value).EndsWith(meat.Key, StringComparison.Ordinal));

    [GeneratedRegex(@"(?<meat>\p{L}+)(?:-(?:öl|butter|aroma)\b|[-\s]gewürz)", RegexOptions.IgnoreCase)]
    private static partial Regex FlavouredProduct();

    /// <summary>
    /// "Seitan-Salami" and "Salami (vegan)" are no meat, so cooked ham is no swap for them, however well its histamine fits.
    /// </summary>
    private bool IsMeatForPlantProduct(Substitution swap, TraitMatch line) =>
        line.Entries.Any(e => e.IsNoMeat || e.Contains.HasFlag(FoodTraits.Meat))
        && !(line.Contains | line.MayContain).HasFlag(FoodTraits.Meat)
        && traits.Match(swap.Fixes?.SubstituteKey ?? swap.ToDisplay).Contains.HasFlag(FoodTraits.Meat);

#pragma warning disable CA1308 // lookup key is lower case by design
    private static string SubstituteKey(string toDisplay)
    {
        var paren = toDisplay.IndexOf('(', StringComparison.Ordinal);
        return (paren >= 0 ? toDisplay[..paren] : toDisplay).Trim().ToLowerInvariant();
    }
#pragma warning restore CA1308
}
