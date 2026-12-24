using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// The complete ingest knowledge base (ADR 0007): histamine from the SIGHI list, lactose
/// from the curated table, food traits from <see cref="TraitMatcher"/>, substitutions from
/// the curated table plus the trait entries. Used during ingest only, never at runtime.
/// </summary>
public sealed partial class KnowledgeBase(
    SighiProfileRepository sighi,
    TraitMatcher traits,
    SubstitutionRepository substitutions,
    NeutralFoods? neutralFoods = null,
    ENumbers? eNumbers = null,
    NameTranslations? nameTranslations = null,
    AllergenFreeFoods? allergenFreeFoods = null) : IIntoleranceProfileLookup, ISubstitutionLookup
{
    private readonly NameTranslations names = nameTranslations ?? NameTranslations.Embedded;

    private readonly NeutralFoods neutral = neutralFoods ?? NeutralFoods.Embedded;

    private readonly AllergenFreeFoods allergenFree = allergenFreeFoods ?? AllergenFreeFoods.Embedded;

    /// <summary>A label line written as an E number ("e330") is looked up under its name ("citronensäure").</summary>
    private readonly ENumbers additives = eNumbers ?? ENumbers.Embedded;

    /// <summary>Note of the automatic "check label" candidate.</summary>
    public const string LabelCheckNote = "Je nach Produkt. Beim Kauf auf das Etikett achten.";

    /// <summary>Knowledge base with the embedded trait and substitution data.</summary>
    public static KnowledgeBase Create(SighiProfileRepository sighi) =>
        new(sighi, TraitMatcher.LoadEmbedded(), new SubstitutionRepository());

    /// <inheritdoc />
    public IntoleranceProfile? LookupProfile(string canonicalName) => LookupProfile(canonicalName, string.Empty);

    /// <summary>
    /// The knowledge base for one recipe whose title names a single meat species: generic cuts
    /// and mince in its lines take that species. Null when the title names none. Without the
    /// portal's categories; <see cref="ForRecipe"/> (<see cref="TraitMatcher.SpeciesOfRecipe"/>) also reads those.
    /// </summary>
    public RecipeTitleKnowledge? ForTitle(string title) => ForRecipe(title, null);

    /// <summary>
    /// The knowledge base for one recipe whose title, or else the portal's categories and
    /// keywords, name a single meat species (<see cref="TraitMatcher.SpeciesOfRecipe"/>).
    /// Null when they name none.
    /// </summary>
    public RecipeTitleKnowledge? ForRecipe(string title, IEnumerable<string>? categories) =>
        traits.SpeciesOfRecipe(title ?? string.Empty, categories) is { } species
            ? new RecipeTitleKnowledge(this, traits, species)
            : null;

    /// <inheritdoc />
    public IntoleranceProfile? LookupProfile(string canonicalName, string rawText)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return Strictest([.. ReadingsOf(canonicalName, rawText).Select(ProfileOf).OfType<IntoleranceProfile>()]);
    }

    private IntoleranceProfile? SingleProfile(string canonicalName, string rawText)
    {
        // A line that is not eaten carries no load, also when its text names a food
        // ("Zahnstocher zum Feststecken des Specks").
        if (neutral.IsNonFood(canonicalName))
        {
            return null;
        }

        var (match, histamine, lactose) = Lookup(additives.Resolve(canonicalName), rawText);
        var known = histamine is not null || lactose is not null
            || match.Contains != FoodTraits.None || match.MayContain != FoodTraits.None;
        return !known ? null : new IntoleranceProfile(
            histamine ?? new HistamineProfile(ToleranceClass.WellTolerated, HistamineMechanisms.None, false),
            new LactoseProfile(lactose ?? LactoseLoad.None))
        {
            Contains = match.Contains,
            MayContain = match.MayContain,
            HeatLabile = match.HeatLabile,
        };
    }

    private (TraitMatch Match, HistamineProfile? Histamine, LactoseLoad? Lactose) Lookup(string canonicalName, string? rawText)
    {
        var whole = LookupOne(canonicalName, rawText);
        var parts = Joined(canonicalName);
        var foods = FoodsInMedium(canonicalName, rawText);
        if (parts.Count == 0 && foods.Count == 0)
        {
            return whole;
        }

        // Word matches see every food in the whole line, entries for a bare name only see a food that
        // lies in something on its own. Histamine and lactose take the worst load of the foods.
        // "Filet in Streifen (Lachs)" says behind the name which food it is, so there the whole line counts too.
        // What the line says of a food ("(laktosefrei)") holds for its load as well; next to "und" it is open which food is meant.
        var loads = JoinedFoods.Parts(canonicalName).Count == 0
            ? foods.ConvertAll(LookupLineFood)
            : [.. parts.Select(p => foods.Count > 0 ? LookupOne(p, p) : WithLactoseInLine(LookupOne(p, p), whole.Match))];
        var histamines = loads.Select(l => l.Histamine)
            .Append(foods.Count > 0 ? whole.Histamine : null)
            .OfType<HistamineProfile>().ToList();
        var histamine = histamines.Count == 0 ? null : Worst(histamines);
        var lactoses = loads.Select(l => l.Lactose).Append(whole.Lactose).OfType<LactoseLoad>().ToList();
        return (WithFoodsInMedium(whole.Match, foods), histamine, lactoses.Count == 0 ? null : lactoses.Max());
    }

    private (TraitMatch Match, HistamineProfile? Histamine, LactoseLoad? Lactose) LookupOne(string canonicalName, string? rawText)
    {
        var match = traits.Match(TraitNameOf(canonicalName, rawText), rawText ?? string.Empty);
        // A maize snack with its flavour behind the name ("Nachos, Käse") has no rating of its own.
        var histamine = sighi.IsSnackWithFlavourInText(TraitMatcher.WithoutExclusions(canonicalName), rawText)
            ? null : HistamineWithCompany(HistamineOfSausageOrDish(match, canonicalName, rawText), canonicalName, rawText);
        histamine = WithAlcoholInLine(histamine, match, canonicalName);
        // Exact curated lactose wins; the word-part match only fills gaps ("Magerquark"),
        // unless the line says more than the name: "Kokosmilch, Pulver" is the powder, not the milk.
        var lactose = match.LactoseFree ? LactoseLoad.None
            : LactoseOfLongerName(match, canonicalName) ?? sighi.ExactLactoseOf(canonicalName) ?? match.Lactose;
        // "Laktosefreie Milch (und Rahm)", "vegane Butter, 2 EL Ayran": the list knows the food of the name, not the dairy behind it.
        if (!match.LactoseFree && lactose < match.Lactose && traits.TakesLactose(canonicalName))
        {
            lactose = match.Lactose;
        }

        return (match, histamine, lactose);
    }

    /// <summary>
    /// "Rinderragout (Rotwein)": the name is rated by its food, so the wine that only the rest of the line names counts
    /// next to it. A food that holds alcohol by itself ("Vanilleextrakt") keeps its own rating.
    /// </summary>
    private HistamineProfile? WithAlcoholInLine(HistamineProfile? histamine, TraitMatch match, string canonicalName) =>
        histamine is not null && match.Contains.HasFlag(FoodTraits.Alcohol)
            && !traits.Match(canonicalName).Contains.HasFlag(FoodTraits.Alcohol)
            && sighi.HistamineOf("alkohol") is { } alcohol
                ? Worst([histamine, alcohol])
                : histamine;

    /// <summary>
    /// Exact list entry first, then the one alias table by whole name or a part word after
    /// the food ("Parmesan" → "Hartkäse", "Knoblauchzehen" → "Knoblauch", "Sojadrink" →
    /// "Sojamilch"). Alcoholic drinks are listed only as "Alkohol", so a drink with the
    /// alcohol trait ("Rotwein", "Kirschwasser") takes that entry. Fish goes by the fish, not
    /// by the cut: "Lachsfilet" would otherwise take the meat entry "Filet". Then the head of
    /// the compound ("Gemüsebrühe" → "Brühe"). Last, the last word of a longer name
    /// ("rote Zwiebeln"), see docs/knowledge-base/sources.md. A plant cream or milk goes by its
    /// plant instead: the head of "Soja-Milch" is dairy milk, which is rated milder.
    /// After alcohol and fish, shapes of a nut ("Haselnusskerne", "Mandelblättchen") are rated as
    /// the nut.
    /// A powder or paste without an entry of its own is rated like its food, so it is never milder.
    /// "Laktosefreier Parmesan" ripens like any other: only the lactose is taken out, so the word is left out here.
    /// Not so "vegan", which makes another food of it.
    /// A sauce nobody lists that certainly holds mustard ("Honig-Senf-Sauce") is rated like mustard.
    /// </summary>
    private HistamineProfile? HistamineOfName(string canonicalName, FoodTraits contains)
    {
        canonicalName = AddingWords.Respell(canonicalName);
        return TraitMatcher.AddedApart(canonicalName) is { } parts
            ? HistamineWithAdded(canonicalName, contains, parts.Food, parts.Added).Histamine
            : HistamineOfWholeName(canonicalName, contains);
    }

    private HistamineProfile? HistamineOfWholeName(string canonicalName, FoodTraits contains)
    {
        canonicalName = SweetNames.AsListed(SausageNames.InSingular(SausageNames.Respell(NutritionalYeasts.Respell(canonicalName))));
        // What the name leaves out ("Tomatensauce ohne Zucker") is no food of it; a nut behind that
        // ("Eis ohne Milch Walnuss") is, next to the food in front.
        var food = TraitMatcher.WithoutExclusions(canonicalName);
        return sighi.HistamineOf(canonicalName)
            ?? sighi.HistamineOfAlias(canonicalName)
            ?? (LactoseFreeWord().Replace(canonicalName, string.Empty).Trim() is { Length: > 0 } plain && plain != canonicalName.Trim()
                ? HistamineOfName(plain, contains) : null)
            ?? (NutForms.NutThatStays(canonicalName) is { } parts ? HistamineOfBoth(parts.Food, parts.Nut)
                : (food == canonicalName ? null : sighi.HistamineOf(food) ?? sighi.HistamineOfAlias(food))
                    ?? (contains.HasFlag(FoodTraits.Alcohol) ? sighi.HistamineOf("alkohol") : null)
                    ?? (contains.HasFlag(FoodTraits.Fish) ? HistamineOfFish(food) : null)
                    ?? (contains.HasFlag(FoodTraits.Meat) ? sighi.HistamineOfKeptMeat(FoodInMedium.WithoutJoinedStates(food)) : null)
                    ?? HistamineOfPart(food, contains)
                    ?? (contains.HasFlag(FoodTraits.Mustard) && SauceWord().IsMatch(food) ? sighi.HistamineOf("senf") : null));
    }

    private HistamineProfile? HistamineOfFish(string food) =>
        (SaltedFish.IsNamedIn(food, IsFish) ? sighi.HistamineOfSaltedFish() : null)
            ?? sighi.HistamineOfFish(food);

    [GeneratedRegex(@"(?<!\p{L})la[ck]tosefrei(?:e[mnrs]?)?(?:\s+|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LactoseFreeWord();

    [GeneratedRegex(@"(?:sauce|so(?:ß|ss)e|dressing|vinaigrette|marinade|dip|creme)[ns]?(?!\p{L})", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SauceWord();

    private HistamineProfile? HistamineOfPowderOrHead(string canonicalName, FoodTraits contains) =>
        sighi.FoodOfPowder(canonicalName) is { } food
            ? HistamineOfName(food, contains)
            : sighi.HistamineOfCompoundHead(canonicalName) ?? sighi.HistamineOfCommonName(canonicalName);

    private static LactoseLoad? LactoseOfLongerName(TraitMatch match, string canonicalName)
    {
        var start = TraitMatcher.Fold(PlantCreams.Respell(canonicalName)) + " ";
        return match.Entries.FirstOrDefault(e => e.Lactose is not null && e.Key.StartsWith(start, StringComparison.Ordinal))?.Lactose;
    }

    /// <inheritdoc />
    public string DisplayName(string canonicalName) =>
        AlternativesOf(AddingWords.Respell(canonicalName ?? string.Empty)) is { } alternatives
            ? string.Join(Or, alternatives.Select(a => AlternativeName(canonicalName!, a)))
            : SingleDisplayName(canonicalName ?? string.Empty);

    /// <inheritdoc />
    public string DisplayName(string canonicalName, string rawText) =>
        DisplayName(ChoiceOf(canonicalName ?? string.Empty, rawText).Name);

    private string SingleDisplayName(string canonicalName)
    {
        if (string.IsNullOrWhiteSpace(canonicalName))
        {
            return "Zutat";
        }

        canonicalName = canonicalName.Replace(AddingWords.OptionalMark, "mit oder ohne", StringComparison.Ordinal);
        var resolved = ColourOfListedFood(additives.Resolve(canonicalName));
        var listed = sighi.DisplayName(resolved);
        return OwnName(resolved, listed) ?? listed;
    }

    /// <summary>
    /// "schwarzer pfeffer" without an entry of its own is rated by the last word ("pfeffer"), so it
    /// is shown by that entry's name too rather than as an unknown, untranslated food.
    /// </summary>
    private string ColourOfListedFood(string canonicalName) =>
        !sighi.IsListed(canonicalName)
            && ColourFirst().Match(canonicalName) is { Success: true } colour
            && sighi.IsListed(colour.Groups["food"].Value)
                ? colour.Groups["food"].Value
                : canonicalName;

    [GeneratedRegex(@"^(?:wei(?:ß|ss)|schwarz|bunt|gr(?:ü|ue)n|rot)er (?<food>\S+)$", RegexOptions.IgnoreCase)]
    private static partial Regex ColourFirst();

    /// <summary>
    /// The line's own food when the list entry it takes its rating from, under its own key, is named
    /// for another food ("Thymian" rated as "Quendel", "Emmentaler" as "Hartkäse"). A synonym or
    /// plural that resolves to another key ("quitten" → "quitte") keeps the list name. Only a
    /// one-word name that names.json knows, so the shown name is spelled right and translated.
    /// </summary>
    private string? OwnName(string canonicalName, string listed)
    {
        var own = canonicalName.Trim();
        if (own.Contains(' ', StringComparison.Ordinal)
            || sighi.ListedKey(own) is not { } key
            || Folded(key) != Folded(own)
            || Folded(listed).Contains(Folded(own), StringComparison.Ordinal))
        {
            return null;
        }

        own = char.ToUpperInvariant(own[0]) + own[1..];
        return names.Knows(own) ? own : null;
    }

#pragma warning disable CA1308 // Lowercase folding only compares two German names.
    private static string Folded(string name) => name.ToLowerInvariant()
        .Replace("ä", "ae", StringComparison.Ordinal)
        .Replace("ö", "oe", StringComparison.Ordinal)
        .Replace("ü", "ue", StringComparison.Ordinal)
        .Replace("ß", "ss", StringComparison.Ordinal);
#pragma warning restore CA1308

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
        return From(canonicalName, SettlingEveryReading([.. ReadingsOf(canonicalName, rawText)
            .Select(reading => (ProfileOf(reading), SwapsOf(reading, context)))]));
    }

    private static IReadOnlyList<Substitution> From(string canonicalName, IReadOnlyList<Substitution> swaps) =>
        swaps.All(s => s.FromCanonical == canonicalName) ? swaps : [.. swaps.Select(s => s with { FromCanonical = canonicalName })];

    private IReadOnlyList<Substitution> SingleSubstitutions(string canonicalName, string rawText, CookingContext context)
    {
        var name = additives.Resolve(canonicalName);
        return name == canonicalName
            ? FindAllOf(canonicalName, rawText, context)
            : [.. FindAllOf(name, rawText, context).Select(s => s with { FromCanonical = canonicalName })];
    }

    private IReadOnlyList<Substitution> FindAllOf(string canonicalName, string rawText, CookingContext context)
    {
        var foods = FoodsInMedium(canonicalName, rawText);
        var match = WithFoodsInMedium(traits.Match(TraitNameOf(canonicalName, rawText), rawText ?? string.Empty), foods);

        var line = string.IsNullOrWhiteSpace(rawText) ? canonicalName : rawText;
        var sideBySide = foods.Count > 1 ? SplitFurther(foods) : FoodsSideBySide(canonicalName);

        var beside = foods.Count < 2 ? FoodsBeside(canonicalName, rawText) : [];

        // Only alternatives of the ingredient itself: "Haferdrink" gets none of the oat entry's.
        var fromTraits = match.HeadEntries
            .SelectMany(e => e.Alternatives, (e, a) => (Entry: e, Swap: LeavingOtherNickel(e, FixesOwnPart(e, a, match), match, line)))
            .Where(x => !IsFreedInLine(x.Entry, x.Swap, match)
                && (x.Swap.Context == context || x.Swap.Context == CookingContext.Any) && !IsAlreadyDone(x.Swap, match, canonicalName))
            // Before the other foods take the gluten off the swap, which tells here that it changes the grain.
            .Select(x => (x.Entry, Swap: WithNutsOfTheRest(x.Entry, WithFructansOfTheRest(x.Entry, ToSubstitution(x.Swap, canonicalName), match, line), match, line)))
            .Select(x => (x.Entry, Swap: foods.Count < 2 ? WithGrainOfTheFoodsBeside(x.Swap, x.Entry, match, beside) : x.Swap))
            .Select(x => WithinItsFood(KeepingMarinade(x.Swap, x.Entry, match), f => traits.Match(f).HeadEntries.Any(e => e.Key == x.Entry.Key)))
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
        if (sideBySide.Count > 1)
        {
            bool IsItsFood(Substitution swap, string name)
            {
                return Curated(name, context).Any(c => c.ToDisplay == swap.ToDisplay);
            }

            curated = [.. curated
                .Select(s => foods.Count < 2 ? s : SettlingOnlyItsFood(s, foods, f => IsItsFood(s, f)))
                .OfType<Substitution>()
                .Select(s => SettlingOnlyItsFood(s, sideBySide, f => IsItsFood(s, f), keepLactose: true))
                .OfType<Substitution>()
                .Select(s => KeepingOtherPollen(s, sideBySide, f => IsItsFood(s, f)))];
        }

        List<Substitution> candidates = [.. curated
            .Where(s => !IsMeatForPlantProduct(s, match))
            .Select(s => s with { FromCanonical = canonicalName })
            .Concat(fromTraits)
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
    /// and "Sojaquark" are no dairy yoghurt or quark. The caller asks only when the ingredient
    /// has no curated swaps of its own ("Rohmilch" keeps its pasteurised milk). A fruit passes its
    /// swaps on only to a line that means pieces of it (<see cref="MeansTheFruit"/>).
    /// </summary>
    private IEnumerable<Substitution> Inherited(string canonicalName, CookingContext context, string? rawText)
    {
        var name = traits.MatchName(canonicalName, rawText);
        var line = traits.Match(canonicalName, rawText ?? string.Empty);
        return name.Entries.All(name.HeadEntries.Contains)
            ? name.HeadEntries
                .Where(e => !e.Fruit || MeansTheFruit(e, canonicalName))
                .SelectMany(e => new[] { e.Key, e.AlternativesOf }.OfType<string>(), (e, key) => (Entry: e, Key: key))
                .DistinctBy(x => x.Key, StringComparer.Ordinal)
                .SelectMany(x => substitutions.FindAll(x.Key, context).Where(s => !IsForFreedFood(x.Entry, s, line)))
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

    /// <summary>"Seitan-Salami" is no meat, so cooked ham is no swap for it, however well its histamine fits.</summary>
    private bool IsMeatForPlantProduct(Substitution swap, TraitMatch line) =>
        line.Entries.Any(e => e.IsNoMeat)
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
