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
    NameTranslations? nameTranslations = null) : IIntoleranceProfileLookup, ISubstitutionLookup
{
    private readonly NameTranslations names = nameTranslations ?? NameTranslations.Embedded;

    private readonly NeutralFoods neutral = neutralFoods ?? NeutralFoods.Embedded;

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
        return AlternativesOf(canonicalName) is { } alternatives
            ? EitherOrProfile(alternatives)
            : SingleProfile(canonicalName, rawText);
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

    /// <summary>
    /// Which rating lists do not know the line (ADR 0070), the one place that decides it:
    /// known is a histamine entry (with alias, fish and compound-head fallbacks) or a checked
    /// neutral food; a trait entry that states traits or lactose leaves only a histamine gap.
    /// A line without a name, or one only a trait-less guard entry or the lactose list knows,
    /// is unknown.
    /// </summary>
    public KnowledgeGap GapOf(string canonicalName, string rawText)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return AlternativesOf(canonicalName) is { } alternatives
            ? alternatives.Max(a => SingleGap(a, a))
            : SingleGap(canonicalName, rawText);
    }

    private KnowledgeGap SingleGap(string canonicalName, string rawText)
    {
        if (string.IsNullOrWhiteSpace(canonicalName))
        {
            return KnowledgeGap.Unknown;
        }

        canonicalName = additives.Resolve(canonicalName);
        if (neutral.Contains(canonicalName))
        {
            return KnowledgeGap.None;
        }

        // "Salz und Pfeffer": every food of a joined line must be known (JoinedFoods).
        if (Joined(canonicalName) is { Count: > 0 } parts)
        {
            var gaps = parts.Select(p => GapOf(p, p)).ToList();
            return gaps.Contains(KnowledgeGap.Unknown) ? KnowledgeGap.Unknown : gaps.Max(); // Histamine > None
        }

        var (match, histamine, _) = Lookup(canonicalName, rawText);
        if (histamine is not null)
        {
            return KnowledgeGap.None;
        }

        // Allergens and lactose count as checked only through a trait entry that states something.
        // Trait-less entries only guard against a wrong match ("drink", "brotaufstrich"), and a
        // lactose value alone says nothing about allergens: both stay unknown. So does a bake
        // whose filling nobody knows ("Blubberstrudel").
        var checkedOtherwise = match.Entries.Any(e => e.States && !(e.Bake && match.OpenFilling));
        return checkedOtherwise ? KnowledgeGap.Histamine : KnowledgeGap.Unknown;
    }

    private (TraitMatch Match, HistamineProfile? Histamine, LactoseLoad? Lactose) Lookup(string canonicalName, string? rawText)
    {
        var whole = LookupOne(canonicalName, rawText);
        if (Joined(canonicalName) is not { Count: > 0 } parts)
        {
            return whole;
        }

        // Traits come from the whole line (word matches already see every food); histamine
        // and lactose take the worst load of the foods it names.
        var loads = parts.Select(p => LookupOne(p, p)).ToList();
        var histamines = loads.Select(l => l.Histamine).OfType<HistamineProfile>().ToList();
        var histamine = histamines.Count == 0 ? null : Worst(histamines);
        var lactoses = loads.Select(l => l.Lactose).Append(whole.Lactose).OfType<LactoseLoad>().ToList();
        return (whole.Match, histamine, lactoses.Count == 0 ? null : lactoses.Max());
    }

    private static HistamineProfile Worst(IReadOnlyList<HistamineProfile> foods) => new(
        foods.Min(h => h.Class),
        foods.Aggregate(HistamineMechanisms.None, (m, h) => m | h.Mechanisms),
        foods.Any(h => h.FreshnessDependent));

    /// <summary>
    /// The foods of a joined line ("salz und pfeffer"), or none when the whole name is a known
    /// food of its own (a neutral food or an exact histamine entry or alias).
    /// </summary>
    private IReadOnlyList<string> Joined(string canonicalName) =>
        JoinedFoods.Parts(canonicalName) is { Count: > 0 } parts
            && !neutral.Contains(canonicalName)
            && sighi.HistamineOf(canonicalName) is null
            && sighi.HistamineOfAlias(canonicalName) is null
                ? parts
                : [];

    private (TraitMatch Match, HistamineProfile? Histamine, LactoseLoad? Lactose) LookupOne(string canonicalName, string? rawText)
    {
        var match = traits.Match(canonicalName, rawText ?? string.Empty);
        // Exact SIGHI entry first, then the one alias table by whole name or a part word after
        // the food ("Parmesan" → "Hartkäse", "Knoblauchzehen" → "Knoblauch", "Sojadrink" →
        // "Sojamilch"). Alcoholic drinks are listed only as "Alkohol", so a drink with the
        // alcohol trait ("Rotwein", "Kirschwasser") takes that entry. Fish goes by the fish, not
        // by the cut: "Lachsfilet" would otherwise take the meat entry "Filet". Then the head of
        // the compound ("Gemüsebrühe" → "Brühe"). Last, the last word of a longer name
        // ("rote Zwiebeln"), see docs/knowledge-base/sources.md. A plant cream or milk goes by its
        // plant instead: the head of "Soja-Milch" is dairy milk, which is rated milder.
        // After alcohol and fish, shapes of a nut ("Haselnusskerne", "Mandelblättchen") are rated as
        // the nut, and nuts a food leaves out ("Nüsse ohne Mandelkerne") do not count.
        // A maize snack with its flavour behind the name ("Nachos, Käse") has no rating of its own.
        var histamine = sighi.IsSnackWithFlavourInText(canonicalName, rawText) ? null : sighi.HistamineOf(canonicalName)
            ?? sighi.HistamineOfAlias(canonicalName)
            ?? (match.Contains.HasFlag(FoodTraits.Alcohol) ? sighi.HistamineOf("alkohol") : null)
            ?? (match.Contains.HasFlag(FoodTraits.Fish) ? sighi.HistamineOfFish(canonicalName) : null)
            ?? (NutForms.WithoutExcludedNuts(canonicalName) is { } food ? LookupOne(food, food).Histamine : null)
            ?? (NutForms.RatedName(canonicalName) is { } nut ? HistamineOfNut(nut) : null)
            ?? (PlantCreams.IsLastWord(canonicalName, out var plant)
                ? sighi.HistamineOfPlantCream(plant)
                : sighi.HistamineOfCompoundHead(canonicalName) ?? sighi.HistamineOfCommonName(canonicalName));
        // Exact curated lactose wins; the word-part match only fills gaps ("Magerquark").
        var lactose = match.LactoseFree ? LactoseLoad.None : sighi.ExactLactoseOf(canonicalName) ?? match.Lactose;
        return (match, histamine, lactose);
    }

    /// <summary>
    /// The rating of a nut, or the worst one of the nut and the food it is in ("mortadella mit
    /// pistazie"). When nobody rated that food, a well tolerated nut would hide that the rest is
    /// unknown; the warning of any other nut stays.
    /// </summary>
    private HistamineProfile? HistamineOfNut(string name)
    {
        var nut = sighi.HistamineOf(name)
            ?? sighi.HistamineOfAlias(name)
            ?? sighi.HistamineOfCompoundHead(name)
            ?? sighi.HistamineOfCommonName(name);
        if (nut is null)
        {
            return null;
        }

        var foods = FoodsInFront(name);
        var rated = foods.OfType<HistamineProfile>().ToList();
        return rated.Count < foods.Count && nut.Class == ToleranceClass.WellTolerated
            ? null
            : Worst([.. rated, nut]);
    }

    /// <summary>
    /// The ratings of the foods in front of a nut; null = a food without one. A word before a hyphen
    /// need not be a food ("rauch-mandel"), but an unknown one may be, so it counts as unrated. A
    /// separate word is mostly an adjective, so it counts only when it is known as a food.
    /// </summary>
    private List<HistamineProfile?> FoodsInFront(string name)
    {
        if (NutForms.FoodBeforeWith(name) is { } food)
        {
            return [LookupOne(food, food).Histamine];
        }

        var foods = NutForms.WordsBefore(name)
            .Select(w => LookupOne(w, w))
            .Where(l => l.Histamine is not null || l.Match.Entries.Any(e => e.States))
            .Select(l => l.Histamine)
            .ToList();
        if (NutForms.WordBeforeHyphen(name) is { } word)
        {
            foods.Add(LookupOne(word, word).Histamine);
        }

        return foods;
    }

    /// <inheritdoc />
    public string DisplayName(string canonicalName) =>
        AlternativesOf(canonicalName ?? string.Empty) is { } alternatives
            ? string.Join(Or, alternatives.Select(SingleDisplayName))
            : SingleDisplayName(canonicalName ?? string.Empty);

    private string SingleDisplayName(string canonicalName)
    {
        if (string.IsNullOrWhiteSpace(canonicalName))
        {
            return "Zutat";
        }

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
    /// Candidates in order of preference: best quality first, then the exact cooking context,
    /// the automatic "check label" candidate last among equals. Duplicates (same display) are dropped.
    /// </summary>
    public IReadOnlyList<Substitution> FindAll(string canonicalName, string rawText, CookingContext context)
    {
        ArgumentNullException.ThrowIfNull(canonicalName);
        return AlternativesOf(canonicalName) is { } alternatives
            ? EitherOrSubstitutions(canonicalName, alternatives, context)
            : SingleSubstitutions(canonicalName, rawText, context);
    }

    private IReadOnlyList<Substitution> SingleSubstitutions(string canonicalName, string rawText, CookingContext context)
    {
        var name = additives.Resolve(canonicalName);
        return name == canonicalName
            ? FindAllOf(canonicalName, rawText, context)
            : [.. FindAllOf(name, rawText, context).Select(s => s with { FromCanonical = canonicalName })];
    }

    private IReadOnlyList<Substitution> FindAllOf(string canonicalName, string rawText, CookingContext context)
    {
        var match = traits.Match(canonicalName, rawText ?? string.Empty);

        // Only alternatives of the ingredient itself: "Haferdrink" gets none of the oat entry's.
        var fromTraits = match.HeadEntries
            .SelectMany(e => e.Alternatives)
            .Where(a => (a.Context == context || a.Context == CookingContext.Any) && !IsAlreadyDone(a, match, canonicalName))
            .Select(a => new Substitution(canonicalName, a.ToDisplay, a.Context, a.Quality, a.Note)
            {
                Fixes = new SubstitutionFixes(a.FixesHistamine, a.FixesLactose, a.FixesTraits,
                    a.ToCanonical ?? SubstituteKey(a.ToDisplay)),
                Ratio = a.Ratio,
                Units = a.Units ?? [],
                NotWhenDefining = a.NotWhenDefining,
            });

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

        var own = substitutions.FindAll(canonicalName, context);
        return [.. own
            .Concat(own.Count == 0 ? Inherited(canonicalName, context) : [])
            .Concat(fromTraits)
            .Concat(labelCheck)
            .DistinctBy(s => s.ToDisplay, StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => (int)s.Quality)
            .ThenBy(s => s.Context == context ? 0 : 1)
            .ThenBy(s => s.LabelCheck ? 1 : 0)];
    }

    /// <summary>
    /// Word variants inherit the curated swaps of their main entry: "Magerquark" and
    /// "Naturjoghurt" (head "quark", "joghurt"), "Jogurt" (alternativesOf "joghurt"). Only from
    /// the ingredient's own name, never from the rest of the line ("Sahne oder Joghurt" gets no
    /// yoghurt swap), and only when the rest of the name is no food of its own: "Haferjoghurt"
    /// and "Sojaquark" are no dairy yoghurt or quark. The caller asks only when the ingredient
    /// has no curated swaps of its own ("Rohmilch" keeps its pasteurised milk). A fruit passes its
    /// swaps on only to a line that means pieces of it (<see cref="MeansTheFruit"/>).
    /// </summary>
    private IEnumerable<Substitution> Inherited(string canonicalName, CookingContext context)
    {
        var name = traits.Match(canonicalName, string.Empty);
        return name.Entries.All(name.HeadEntries.Contains)
            ? name.HeadEntries
                .Where(e => !e.Fruit || MeansTheFruit(e, canonicalName))
                .SelectMany(e => (string?[])[e.Key, e.AlternativesOf])
                .OfType<string>()
                .Distinct(StringComparer.Ordinal)
                .SelectMany(key => substitutions.FindAll(key, context))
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

#pragma warning disable CA1308 // lookup key is lower case by design
    private static string SubstituteKey(string toDisplay)
    {
        var paren = toDisplay.IndexOf('(', StringComparison.Ordinal);
        return (paren >= 0 ? toDisplay[..paren] : toDisplay).Trim().ToLowerInvariant();
    }
#pragma warning restore CA1308
}
