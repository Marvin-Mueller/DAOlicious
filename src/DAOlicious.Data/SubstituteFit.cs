using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// For the substitute sheet (docs/features/substitutes.md): for whom at the table a stored candidate does not fit,
/// and why. Reads only the stored flag (runtime stays read-only), same rules as the choice of
/// the substitute (<see cref="PartialSubstitution.IsFineFor"/>), so the sheet never says
/// "fits" where the recipe page would not offer it.
/// </summary>
/// <param name="NotFor">Positions in the audience the candidate does not fit.</param>
/// <param name="Concerns">What its remaining load brings for those people; null when nothing (or a legacy candidate).</param>
public sealed record SubstituteFit(IReadOnlyList<int> NotFor, Concerns? Concerns)
{
    /// <summary>True when the candidate fits everyone in the audience.</summary>
    public bool FitsAll => NotFor.Count == 0;

    /// <summary>Checks one stored candidate of a flag against every person of the audience.</summary>
    public static SubstituteFit For(FlaggedIngredientDto flag, SubstitutionDto candidate, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(candidate);
        ArgumentNullException.ThrowIfNull(audience);

        var domainFlag = RecipeEvaluation.ToDomain(flag);
        var domainCandidate = RecipeEvaluation.ToDomain(candidate);
        List<int> notFor = [.. Enumerable.Range(0, audience.Count)
            .Where(i => !PartialSubstitution.IsFineFor(domainCandidate, domainFlag, audience[i]))];
        if (notFor.Count == 0 || domainCandidate.Remaining is null)
        {
            return new SubstituteFit(notFor, null);
        }

        // The cooked form of the same food is judged per person like the line itself, cooked, and
        // any other substitute by its load cooked where its line is, so the sheet never names a
        // kind that person takes cooked (TraitHeatRule.LeavesProblem).
        IReadOnlyList<IntoleranceSettings> people = [.. notFor.Select(i => audience[i])];
        var concerns = domainCandidate.Cooks
            ? VerdictRule.ConcernsFor(TraitHeatRule.AsCooked(domainFlag), people)
            : PerPerson(domainCandidate, domainFlag, people);
        var any = concerns.Histamine || concerns.Lactose || concerns.Personal
            || concerns.Traits != FoodTraits.None || concerns.UncertainTraits != FoodTraits.None;
        return new SubstituteFit(notFor, any ? concerns : null);
    }

    /// <summary>What the load brings for each person, cooked where its line is, joined for the sheet.</summary>
    private static Concerns PerPerson(Substitution candidate, FlaggedIngredient flag, IReadOnlyList<IntoleranceSettings> people)
    {
        var each = people.Select(p => VerdictRule.ConcernsFor(TraitHeatRule.RemainingFor(candidate, flag, p)!, [p])).ToList();
        var traits = each.Aggregate(FoodTraits.None, (all, c) => all | c.Traits);
        return new Concerns(
            Histamine: each.Any(c => c.Histamine),
            Lactose: each.Any(c => c.Lactose),
            Traits: traits,
            UncertainTraits: each.Aggregate(FoodTraits.None, (all, c) => all | c.UncertainTraits) & ~traits);
    }

    /// <summary>
    /// The remaining load as a flag of its own, so the "why" wording can name it
    /// ("contains gluten"); null for a legacy candidate without a stored load.
    /// </summary>
    public static FlaggedIngredientDto? RemainingAsFlag(SubstitutionDto candidate)
    {
        ArgumentNullException.ThrowIfNull(candidate);
        return candidate.Remaining is { } r
            ? new FlaggedIngredientDto(
                DisplayName: candidate.ToDisplay,
                Role: "Supporting",
                HistamineClass: r.HistamineClass,
                Mechanisms: [],
                FreshnessDependent: r.FreshnessDependent,
                Lactose: r.Lactose,
                SuggestedSubstitution: null,
                Contains: r.Contains,
                MayContain: r.MayContain)
            : null;
    }
}
