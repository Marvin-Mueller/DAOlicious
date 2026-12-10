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

        var parts = canonicalName.Split(Or, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 && parts.All(p => SingleGap(p, p) != KnowledgeGap.Unknown) ? parts : null;
    }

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
    /// alternative are left out: they only clear that one alternative.
    /// </summary>
    private IReadOnlyList<Substitution> EitherOrSubstitutions(string canonicalName, string[] alternatives, CookingContext context)
    {
        var picks = alternatives.Select(a => new Substitution(
            canonicalName, SingleDisplayName(a), CookingContext.Any, SubstitutionQuality.Equivalent, EitherOrNote)
        {
            Fixes = new SubstitutionFixes(true, true, ~FoodTraits.None, a),
        });
        var swaps = alternatives
            .SelectMany(a => SingleSubstitutions(a, a, context))
            .Where(s => !s.LabelCheck)
            .Select(s => s with { FromCanonical = canonicalName });
        return [.. picks.Concat(swaps).DistinctBy(s => s.ToDisplay, StringComparer.OrdinalIgnoreCase)];
    }
}
