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
            ? new RecipeTitleKnowledge(this, species)
            : null;

    /// <inheritdoc />
    public IntoleranceProfile? LookupProfile(string canonicalName, string rawText)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return Strictest([.. ReadingsOf(canonicalName, rawText).Select(ProfileOf).OfType<IntoleranceProfile>()]);
    }

    private IntoleranceProfile? SingleProfile(string canonicalName, string rawText, string? line = null)
    {
        // A line that is not eaten carries no load, also when its text names a food
        // ("Zahnstocher zum Feststecken des Specks").
        if (neutral.IsNonFood(canonicalName))
        {
            return null;
        }

        var (match, histamine, lactose) = Lookup(additives.Resolve(canonicalName), rawText, line);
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

    private (TraitMatch Match, HistamineProfile? Histamine, LactoseLoad? Lactose) Lookup(string canonicalName, string? rawText, string? line = null)
    {
        var (match, histamine, lactose) = LookupFoods(canonicalName, rawText, line ?? rawText);
        return (match, WithMustardInLine(histamine, canonicalName, rawText), lactose);
    }

    private (TraitMatch Match, HistamineProfile? Histamine, LactoseLoad? Lactose) LookupFoods(string canonicalName, string? rawText, string? line)
    {
        var whole = LookupOne(canonicalName, rawText, line);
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
            : [.. parts.Select(p => foods.Count > 0 ? LookupOne(p, p, line) : WithLactoseInLine(LookupOne(p, p, line), whole.Match))];
        var histamines = loads.Select(l => l.Histamine)
            .Append(foods.Count > 0 ? whole.Histamine : null)
            .OfType<HistamineProfile>().ToList();
        var histamine = WithAlcoholInLine(histamines.Count == 0 ? null : Worst(histamines), whole.Match, canonicalName, line);
        // "Schweinelende – aus der Dose": the food of the medium was looked up by its name alone.
        histamine = WithMeatStateInLine(histamine, canonicalName, line);
        var lactoses = loads.Select(l => l.Lactose).Append(whole.Lactose).OfType<LactoseLoad>().ToList();
        return (WithFoodsInMedium(whole.Match, foods), histamine, lactoses.Count == 0 ? null : lactoses.Max());
    }

    private (TraitMatch Match, HistamineProfile? Histamine, LactoseLoad? Lactose) LookupOne(string canonicalName, string? rawText, string? line = null)
    {
        var match = WithNamedOil(traits.Match(TraitNameOf(canonicalName, rawText), rawText ?? string.Empty), rawText);
        // A maize snack with its flavour behind the name ("Nachos, Käse") has no rating of its own.
        var histamine = sighi.IsSnackWithFlavourInText(TraitMatcher.WithoutExclusions(canonicalName), rawText)
            ? null : HistamineWithCompany(HistamineOfSausageOrDish(match, canonicalName, rawText), canonicalName, rawText);
        histamine = WithMeatStateInLine(WithAlcoholInLine(histamine, match, canonicalName, rawText), canonicalName, line ?? rawText);
        histamine = WithCannedFishInLine(histamine, match, line ?? rawText);
        // Exact curated lactose wins; the word-part match only fills gaps ("Magerquark"),
        // unless the line says more than the name: "Kokosmilch, Pulver" is the powder, not the milk.
        var lactose = match.LactoseFree ? LactoseLoad.None
            : ListedLactoseOf(canonicalName, match) ?? match.Lactose;
        // "Laktosefreie Milch (und Rahm)", "vegane Butter, 2 EL Ayran": the list knows the food of the name, not the dairy behind it.
        if (!match.LactoseFree && lactose < match.Lactose && traits.TakesLactose(canonicalName))
        {
            lactose = match.Lactose;
        }

        return (match, histamine, lactose);
    }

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
    /// A powder or paste without an entry of its own is rated like its food, so it is never milder,
    /// and one of several foods ("Tomaten-Paprika-Paste") like the strictest of them.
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
        canonicalName = FondueNames.AsListed(SweetNames.AsListed(BorrowedNames.AsListed(SausageNames.InSingular(SausageNames.Respell(NutritionalYeasts.Respell(EnglishNutButters.Respell(canonicalName)))))));
        // What the name leaves out ("Tomatensauce ohne Zucker") is no food of it; a nut behind that
        // ("Eis ohne Milch Walnuss") is, next to the food in front.
        var food = TraitMatcher.WithoutExclusions(canonicalName);
        var prepared = TraitMatcher.WithoutExclusionsAsPrepared(canonicalName);
        return sighi.HistamineOf(canonicalName)
            ?? sighi.HistamineOfAlias(canonicalName)
            ?? (LactoseFreeWord().Replace(canonicalName, string.Empty).Trim() is { Length: > 0 } plain && plain != canonicalName.Trim()
                ? HistamineOfName(plain, contains) : null)
            ?? WithOtherFoodsOfPowder(food, NutForms.NutThatStays(canonicalName) is { } parts ? HistamineOfBoth(parts.Food, parts.Nut)
                : (prepared != food && contains.HasFlag(FoodTraits.Meat) ? sighi.HistamineOfKeptMeat(FoodInMedium.WithoutJoinedStates(prepared)) : null)
                    ?? (food == canonicalName ? null : sighi.HistamineOf(food) ?? sighi.HistamineOfAlias(food))
                    ?? (contains.HasFlag(FoodTraits.Alcohol) ? sighi.HistamineOf("alkohol") : null)
                    ?? (contains.HasFlag(FoodTraits.Fish) ? HistamineOfFish(food) : null)
                    ?? (contains.HasFlag(FoodTraits.Meat) ? sighi.HistamineOfKeptMeat(FoodInMedium.WithoutJoinedStates(food)) : null)
                    ?? (PlantGravlax.AsPlant(food) is { } plant ? HistamineOfCuredPlant(plant, contains) : HistamineOfPart(food, contains))
                    ?? HistamineOfMustardSauce(food, contains));
    }

    private HistamineProfile? HistamineOfFish(string food) =>
        (SaltedFish.IsNamedIn(food, IsFish) ? sighi.HistamineOfSaltedFish() : null)
            ?? sighi.HistamineOfDriedFish(food, IsFish)
            ?? sighi.HistamineOfFish(food);

    [GeneratedRegex(@"(?<!\p{L})la[ck]tosefrei(?:e[mnrs]?)?(?:\s+|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex LactoseFreeWord();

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
}
