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
    /// " oder ", a list entry of its own, or a part the knowledge base does not know at all
    /// ("frische oder getrocknete Kräuter" is one food with two states, not two foods).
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
            || neutral.Contains(canonicalName))
        {
            return null;
        }

        string[] parts = [.. FoodInMedium.Alternatives(
            [.. canonicalName.Split(Or, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Select((part, i) => i == 0 ? part : OfferedFreeWords.WithoutOffer(part))])];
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

    private static string RespelledName(string canonicalName, string? rawText) =>
        OfferedFreeWords.WithAddedFoods(AddingWords.Respell(canonicalName), rawText ?? string.Empty);

    /// <summary>
    /// The line as it is rated: without its offers, with "mit oder ohne" as one word, what it leaves to choose, and
    /// the texts the histamine of everything it adds is read from.
    /// </summary>
    private ((string Name, string Line) Plain, (string Name, string Line) Whole, string[]? Alternatives) WithoutOffers(string canonicalName, string? rawText)
    {
        var name = RespelledName(canonicalName, rawText);
        var (choice, alternatives) = ChoiceOf(name, rawText);
        var plain = OfferedFreeWords.Drop(name, rawText ?? string.Empty);
        return (plain, WholeLine(name, rawText, (choice, plain.Line)), alternatives);
    }

    /// <summary>
    /// An offered exclusion is gone from the rated line ("Reis, bei Bedarf ohne Salz, mit Tomaten"), but the food
    /// added behind it still has to be found, so here its "ohne" stays.
    /// </summary>
    private (string Name, string Line) WholeLine(string canonicalName, string? rawText, (string Name, string Line) rated)
    {
        var (name, line) = (OfferedFreeWords.WithCertainExclusions(canonicalName), OfferedFreeWords.WithCertainExclusions(rawText ?? string.Empty));
        return name == canonicalName && line == (rawText ?? string.Empty)
            ? rated
            : (ChoiceOf(name, line).Name, OfferedFreeWords.Drop(name, line).Line);
    }

    /// <summary>
    /// "Reis mariniert aus der Dose" is a food nobody rated, not a state of the next one, so the
    /// line stays split although its last word is known. "Suppe aus der Dose" is one by its pack, and
    /// in "Suppe oder Poulet mariniert" the state is said of the meat alone.
    /// </summary>
    private bool IsKeptFood(string alternative) => FoodInMedium.FoodOfKept(alternative) is { } food && Known(food);

    private bool Known(string canonicalName) => SingleGap(canonicalName, canonicalName, canonicalName) != KnowledgeGap.Unknown;

    /// <summary>The recipe's own words, or for a state that took over its food "Mais, tiefgekühlt".</summary>
    private string AlternativeName(string canonicalName, string alternative) =>
        SingleDisplayName(canonicalName.Contains(alternative.Split(' ')[0], StringComparison.Ordinal)
            ? alternative
            : FoodInMedium.StateBehind(alternative));

    /// <summary>Worst of the alternatives on every axis; null when none of them carries anything.</summary>
    private IntoleranceProfile? EitherOrProfile(string[] alternatives)
    {
        var profiles = alternatives.Select(a => SingleProfile(a, a)).OfType<IntoleranceProfile>().ToList();
        if (profiles.Count == 0)
        {
            return null;
        }

        var load = profiles.Select(p => p.ToLoad()).Aggregate((a, b) => a.Combine(b));
        var mechanisms = profiles.Aggregate(HistamineMechanisms.None, (all, p) => all | p.Histamine.Mechanisms);
        return new IntoleranceProfile(
            new HistamineProfile(load.Histamine, mechanisms, load.FreshnessDependent),
            new LactoseProfile(load.Lactose))
        {
            Contains = load.Contains,
            MayContain = load.MayContain,
        };
    }

    /// <summary>
    /// Every alternative as a substitute that replaces the whole line and keeps only its own
    /// load, then the curated swaps of each alternative. "Check the label" candidates of an
    /// alternative are left out: they only clear that one alternative. With an unknown
    /// alternative ("tomate oder jackfruit") no pick is offered, as before the split:
    /// the line keeps its unknown gap, and only the known parts' own swaps are listed.
    /// </summary>
    private IReadOnlyList<Substitution> EitherOrSubstitutions(string canonicalName, string[] alternatives, CookingContext context)
    {
        var known = alternatives.Where(Known).ToArray();
        var picks = known.Length < alternatives.Length ? [] : alternatives.Select(a => new Substitution(
            canonicalName,
            AlternativeName(canonicalName, a),
            CookingContext.Any, SubstitutionQuality.Equivalent, EitherOrNote)
        {
            Fixes = new SubstitutionFixes(true, true, ~FoodTraits.None, a),
        });
        var swaps = known
            .SelectMany(a => SingleSubstitutions(a, a, context))
            .Where(s => !s.LabelCheck)
            .Select(s => s with { FromCanonical = canonicalName });
        return [.. picks.Concat(swaps).DistinctBy(s => s.ToDisplay, StringComparer.OrdinalIgnoreCase)];
    }
}
