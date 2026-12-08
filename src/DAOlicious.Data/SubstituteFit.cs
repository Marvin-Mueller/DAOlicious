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
        if (notFor.Count == 0 || domainCandidate.Remaining is not { } load)
        {
            return new SubstituteFit(notFor, null);
        }

        var concerns = VerdictRule.ConcernsFor(load, [.. notFor.Select(i => audience[i])]);
        var any = concerns.Histamine || concerns.Lactose || concerns.Traits != FoodTraits.None || concerns.UncertainTraits != FoodTraits.None;
        return new SubstituteFit(notFor, any ? concerns : null);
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
