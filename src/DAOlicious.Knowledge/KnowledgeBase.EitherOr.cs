using System.Text.RegularExpressions;
using DAOlicious.Domain;

namespace DAOlicious.Knowledge;

/// <summary>
/// "A oder B" lines ("Rapsöl oder Olivenöl", "Rahm oder Milch"): the recipe lets the cook pick.
/// Each alternative is rated on its own, the line carries the worst of them, so no alternative
/// hides a flag, and every alternative is offered as a substitute of its own ("take the
/// olive oil"), so a person for whom one of them is fine gets "with adjustment", not "doesn't
/// fit" (docs/knowledge-base/sources.md, "Either-or lines").
/// </summary>
public sealed partial class KnowledgeBase
{
    /// <summary>Note of the substitute that picks one of the recipe's own alternatives.</summary>
    public const string EitherOrNote = "Das Rezept lässt die Wahl: nimm diese Variante.";

    private const string Or = " oder ";

    /// <summary>
    /// The alternatives of an either-or name, or null when the name is a single food: no
    /// " oder ", a list entry of its own, a dough for either of two bakes, varieties of a tomato, or a part the knowledge
    /// base does not know at all ("frische oder getrocknete Kräuter" is one food with two states, not
    /// two foods).
    /// When a part is known but the whole name is not fully known ("tomate oder jackfruit" would
    /// only match the tomato's traits, not its histamine), the line is still split, so the
    /// unknown part does not hide the known part's flags; the line then carries the unknown gap.
    /// Of three or more foods the whole name is looked up by its last one alone, so an unknown
    /// one in the middle would hide the first ("salami oder soppressata oder poulet").
    /// </summary>
    private string[]? AlternativesOf(string canonicalName)
    {
        if (!canonicalName.Contains(Or, StringComparison.Ordinal)
            || sighi.HistamineOf(canonicalName) is not null
            || sighi.HistamineOfAlias(canonicalName) is not null
            || traits.IsDoughForEither(canonicalName)
            || BorrowedNames.IsOneTomato(canonicalName)
            || neutral.Contains(canonicalName))
        {
            return null;
        }

        string[] written = [.. SplitCherryNames.KeepWhole(FondueNames.WithWholePair(canonicalName).Split(Or, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries), Or)
            .Select((part, i) => i == 0 ? part : OfferedFreeWords.WithoutOffer(part))];
        // "lachs mit basilikum frisch oder geräuchert": two states of what is on the line, not two foods. "In der dose oder
        // tiefgekühlt" must be split, or what the food lies in and the state would be read as one medium. Not so with a food
        // behind the medium ("mozzarella in scheiben mit tomaten frisch oder getrocknet"), whose states they are.
        var isMediumOrState = FoodInMedium.NamesMedium(FoodInMedium.BehindLastMit(written[0])) && written.Skip(1).All(FoodInMedium.IsState);
        if (WithWord().IsMatch(canonicalName) && written.Skip(1).All(OnlyDescribes) && !isMediumOrState)
        {
            return null;
        }

        string[] parts = [.. FoodInMedium.Alternatives(written)];
        if (parts.Length < 2)
        {
            return null;
        }

        var unknown = parts.Where(p => !Known(p)).ToList();
        return unknown.Count == 0
            || (unknown.Count < parts.Length
                && (parts.Length > 2
                    || unknown.Exists(p => FoodInMedium.NamesPackBehind(p) || IsKeptFood(p))
                    || parts.Any(p => IsKeptFood(p) && KeptMeat(p) is not null)
                    || SingleGap(canonicalName, canonicalName, canonicalName) != KnowledgeGap.None))
                    ? parts
                    : null;
    }

    /// <summary>
    /// The name without the free-from words the line only offers, and its alternatives. An alternative keeps its
    /// own word only next to foods the lists know: "normales oder evtl. glutenfreies Mehl" is one flour, and
    /// its first half names no food that could be picked instead.
    /// </summary>
    private (string Name, string[]? Alternatives) ChoiceOf(string canonicalName, string? rawText)
    {
        var line = AddingWords.Respell(rawText ?? string.Empty);
        var choice = OfferedFreeWords.DropFromChoice(canonicalName, line);
        var alternatives = AlternativesOf(AddingWords.Respell(choice));
        if (alternatives is null || Array.TrueForAll(alternatives, Known))
        {
            return (choice, alternatives);
        }

        var plain = OfferedFreeWords.Drop(canonicalName, line).Name;
        return plain == choice ? (choice, alternatives) : (plain, AlternativesOf(AddingWords.Respell(plain)));
    }

    /// <summary>
    /// "Würstchen aus Soja oder Weiderind" says what one sausage is made of. Split, the sausage would be
    /// one of soy, and the meat would be gone with the animal nobody knows.
    /// </summary>
    private bool HasMeatOnlyAsAWhole(string canonicalName, string[] alternatives) =>
        Array.Exists(alternatives, a => SingleGap(a, a, a) is KnowledgeGap.Unknown or KnowledgeGap.Allergens)
        && traits.Match(canonicalName, canonicalName).Contains.HasFlag(FoodTraits.Meat)
        && !Array.Exists(alternatives, a => traits.Match(a, a).Contains.HasFlag(FoodTraits.Meat));

    /// <summary>
    /// "Reis mariniert aus der Dose" is a food nobody rated, not a state of the next one, so the
    /// line stays split although its last word is known. "Suppe aus der Dose" is one by its pack, and
    /// in "Suppe oder Poulet mariniert" the state is said of the meat alone.
    /// </summary>
    private bool IsKeptFood(string alternative) => FoodInMedium.FoodOfKept(alternative) is { } food && Known(food);

    private bool Known(string canonicalName) => SingleGap(canonicalName, canonicalName, canonicalName) != KnowledgeGap.Unknown;

    /// <summary>
    /// Whether what stands behind an "oder" can be cooked instead of the food in front. "Hauptgang mit Butter" is
    /// known by its butter alone, and a word no list knows may be no food at all. Behind "aus", "von" and "vom" stands
    /// what the food itself is made of ("Saft von 1 Zitrone"), so they belong to it.
    /// </summary>
    private bool IsFoodToPick(string alternative) =>
        Known(alternative) && Known(InFrontOfCompany().Match(alternative).Value);

    [GeneratedRegex(@"^.+?(?=\s+(?:mit|in|im|an|am|auf|bei)\s|(?<!\s(?:von|aus)(?:\s+(?:je|ca\.?|etwa|bis|\d\S*))*)\s+\d|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex InFrontOfCompany();

    /// <summary>The recipe's own words, or for a state that took over its food "Mais, tiefgekühlt".</summary>
    private string AlternativeName(string canonicalName, string alternative) =>
        SingleDisplayName(canonicalName.Contains(alternative.Split(' ')[0], StringComparison.Ordinal)
            ? alternative
            : FoodInMedium.StateBehind(alternative));

    /// <summary>Worst of the alternatives on every axis; null when none of them carries anything.</summary>
    private IntoleranceProfile? EitherOrProfile(string canonicalName, string[] alternatives, string rawText)
    {
        // "Gurken (mit Sellerie) oder Tomaten": a note only adds to its alternative. "Laktosefrei" behind the
        // last one may be meant for that one alone, so it takes nothing away. How a meat is kept is read from the whole
        // line: in "Rinderfilet oder Forelle, geräuchert" only the fish is certainly smoked.
        var profiles = alternatives.Select(a => SingleProfile(a, a))
            .Concat(alternatives.Zip(FoodNotes.OfAlternatives(rawText, alternatives), (a, note) => SingleProfile(a, note, rawText)))
            .OfType<IntoleranceProfile>().ToList();
        if (profiles.Count == 0)
        {
            return null;
        }

        var load = profiles.Select(p => p.ToLoad()).Aggregate((a, b) => a.Combine(b));
        var mechanisms = profiles.Aggregate(HistamineMechanisms.None, (all, p) => all | p.Histamine.Mechanisms);
        var whole = HasMeatOnlyAsAWhole(canonicalName, alternatives) ? traits.Match(canonicalName, canonicalName) : TraitMatch.Empty;
        return new IntoleranceProfile(
            new HistamineProfile(load.Histamine, mechanisms, load.FreshnessDependent),
            new LactoseProfile(load.Lactose))
        {
            Contains = load.Contains | whole.Contains,
            MayContain = (load.MayContain | whole.MayContain) & ~(load.Contains | whole.Contains),
        };
    }

    /// <summary>
    /// Every alternative as a substitute that replaces the whole line and keeps only its own
    /// load, then the curated swaps of each alternative. "Check the label" candidates of an
    /// alternative are left out: they only clear that one alternative. With an unknown
    /// alternative ("tomate oder jackfruit") no pick is offered, as before the split:
    /// the line keeps its unknown gap, and only the known parts' own swaps are listed. In "oliven mit reis oder
    /// salami" the olives stay whatever the cook picks, so a swap of the salami does not settle their histamine.
    /// </summary>
    private IReadOnlyList<Substitution> EitherOrSubstitutions(string canonicalName, string[] alternatives, string rawText, CookingContext context)
    {
        var known = alternatives.Where(Known).ToArray();
        var picks = known.Length < alternatives.Length || !alternatives.Skip(1).All(IsFoodToPick) ? [] : alternatives.Zip(FoodNotes.OfAlternatives(rawText, alternatives), WithFoodOfTheLine).Select(pick => new Substitution(
            canonicalName,
            AlternativeName(canonicalName, pick.Shown),
            CookingContext.Any, SubstitutionQuality.Equivalent, EitherOrNote)
        {
            Fixes = FixesOfPick(pick.Name, pick.Note, rawText),
        });
        var ownLoads = LoadsOfSingleFoods(canonicalName, alternatives, rawText);
        List<LineFood> inFront = WithWord().IsMatch(alternatives[0]) ? [.. FoodsSideBySide(alternatives[0]).SkipLast(1)] : [];
        var swaps = known
            .SelectMany(a => SingleSubstitutions(a, a, context).Select(s => LeavingWhatStays(a, s)))
            .OfType<Substitution>()
            .Concat(HasMeatOnlyAsAWhole(canonicalName, alternatives) ? SingleSubstitutions(canonicalName, canonicalName, context) : [])
            .Where(s => !s.LabelCheck)
            .Select(s => s with { FromCanonical = canonicalName });
        return [.. picks.Concat(swaps).DistinctBy(s => s.ToDisplay, StringComparer.OrdinalIgnoreCase)];

        // "Alkoholfreier" of "alkoholfreier oder normaler Rotwein" is a wine too, and holds what its word does not free it of.
        (string Shown, string Name, string Note) WithFoodOfTheLine(string alternative, string note)
        {
            return OfferedFreeWords.WithFoodOfTheLine(alternative, alternatives) is { } whole
                ? (whole.Text, whole.Name, whole.Text)
                : (alternative, alternative, note);
        }

        Substitution? LeavingWhatStays(string alternative, Substitution swap)
        {
            var besideOthers = alternative == alternatives[0] ? swap : LeavingOtherHistamine(swap, inFront, _ => false);
            return ownLoads.TryGetValue(alternative, out var own) ? InsteadOfTheChoice(swap, own) : besideOthers;
        }
    }

    /// <summary>
    /// The load of each alternative when all of them are one plain food, else none. A food next to the choice ("Nudeln mit
    /// Salami oder Schmand") or a note with a load of its own ("Gurken (mit Sellerie) oder Tomaten") may stay in the
    /// dish whatever is picked, so such a line is not read as a plain choice.
    /// </summary>
    private Dictionary<string, IngredientLoad> LoadsOfSingleFoods(string canonicalName, string[] alternatives, string rawText)
    {
        var loads = new Dictionary<string, IngredientLoad>(StringComparer.Ordinal);
        if (HasMeatOnlyAsAWhole(canonicalName, alternatives) || !SaysOnlyTheChoice(canonicalName, rawText))
        {
            return loads;
        }

        foreach (var (alternative, note) in alternatives.Zip(FoodNotes.OfAlternatives(rawText, alternatives)))
        {
            var own = SingleProfile(alternative, alternative)?.ToLoad() ?? IngredientLoad.Harmless;
            var isPlain = (alternative == alternatives[0] ? Known(alternative) : IsFoodToPick(alternative))
                && NamesOneFood(alternative)
                && FoodsSideBySide(alternative).Count < 2
                && FoodsInMedium(alternative, alternative).Count < 2
                && !alternative.Contains(AddingWords.OptionalMark, StringComparison.Ordinal)
                && (SingleProfile(alternative, note)?.ToLoad() ?? IngredientLoad.Harmless) == own;
            if (!isPlain)
            {
                return [];
            }

            loads[alternative] = own;
        }

        return loads;
    }

    /// <summary>
    /// A swap for one food of a plain choice is that food picked and then replaced: "Kochschinken" for "Salami oder Schmand"
    /// brings neither the salami nor the sour cream. Like a pick it settles the whole line and leaves only what the
    /// swap does not take from its own food. The cooked form of a food is rated by the line itself.
    /// </summary>
    private static Substitution InsteadOfTheChoice(Substitution swap, IngredientLoad own) =>
        swap.Fixes is not { Cooks: false } fixes ? swap : swap with
        {
            Fixes = fixes with
            {
                Histamine = true,
                Lactose = true,
                Traits = ~FoodTraits.None,
                KeptPollen = FoodTraits.None,
                Brings = new IngredientLoad(
                    fixes.Histamine ? ToleranceClass.WellTolerated : own.Histamine,
                    !fixes.Histamine && own.FreshnessDependent,
                    fixes.Lactose ? LactoseLoad.None : own.Lactose,
                    own.Contains & ~fixes.RemovedTraits,
                    own.MayContain & ~fixes.RemovedTraits).Combine(fixes.Brings ?? IngredientLoad.Harmless),
            },
        };

    /// <summary>
    /// Picking the gherkins of "Essiggurken (mit Sellerie) oder Tomaten" leaves the celery of their note in
    /// the dish: the pick settles the whole line and brings what its own note says.
    /// </summary>
    private SubstitutionFixes FixesOfPick(string alternative, string note, string line) =>
        new(true, true, ~FoodTraits.None, alternative) { Brings = SingleProfile(alternative, note, line)?.ToLoad() };
}
