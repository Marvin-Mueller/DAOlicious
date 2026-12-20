using DAOlicious.Domain;

namespace DAOlicious.Ingest.Cli;

/// <summary>
/// Applies a household's homemade links to a freshly rated recipe (ADR 0073): the domain merge
/// rule decides role, amounts and <c>via</c>; the stored flags of the homemade recipe keep their
/// names, translations and substitutes as they were written when it was rated.
/// </summary>
internal static class HomemadeOverlay
{
    /// <summary>Merged flags for the verdict and their output, in the same order.</summary>
    public static (List<FlaggedIngredient> Flags, List<FlagOutputDto> Output) Apply(
        IReadOnlyList<FlaggedIngredient> flags,
        IReadOnlyList<FlagOutputDto> output,
        RecipeInputDto input,
        IReadOnlyList<HomemadeInputDto> homemade)
    {
        List<HomemadeLink> links = [.. homemade.Select(h => Link(h, input))];
        var traced = HomemadeMerge.Trace(flags, links);
#pragma warning disable CA1308 // lower case is the JSON contract
        List<FlagOutputDto> merged =
        [
            .. traced.Select(m => m.Link is not { } l
                ? output[m.Index]
                : homemade[l].Flags[m.Index] with
                {
                    Role = m.Flag.Role.ToString().ToLowerInvariant(),
                    Grams = m.Flag.Grams,
                    Doses = IngestProcessor.DoseNames(m.Flag.Doses),
                    Via = m.Flag.Via,
                }),
        ];
#pragma warning restore CA1308
        return ([.. traced.Select(m => m.Flag)], merged);
    }

    private static HomemadeLink Link(HomemadeInputDto homemade, RecipeInputDto input)
    {
        var lines = input.Ingredients
            .Where(l => string.Equals(l.CanonicalName.Trim(), homemade.CanonicalName.Trim(), StringComparison.OrdinalIgnoreCase))
            .ToList();
        var role = lines.Count == 0 ? StructuralRole.Supporting : lines.Max(l => ParseRole(l.Role));
        var total = HomemadeMerge.TotalOf([.. lines.Select(l => (l.Amount is { } a ? (decimal?)a : null, l.Unit))]);
        var scale = HomemadeMerge.ScaleOf(
            total?.Amount, total?.Unit, input.Servings,
            homemade.YieldAmount, homemade.YieldUnit, homemade.Servings);
        return new HomemadeLink(homemade.CanonicalName, homemade.RecipeId, [.. homemade.Flags.Select(ToDomain)], role, scale);
    }

    /// <summary>A stored flag back as the domain record; unknown values read on the safe side.</summary>
    internal static FlaggedIngredient ToDomain(FlagOutputDto dto) => new(
        DisplayName: dto.DisplayName,
        Role: ParseRole(dto.Role),
        HistamineClass: Parse(dto.HistamineClass, ToleranceClass.Avoid),
        Mechanisms: (dto.Mechanisms ?? []).Aggregate(HistamineMechanisms.None, (all, n) => all | Parse(n, HistamineMechanisms.None)),
        FreshnessDependent: dto.FreshnessDependent,
        Lactose: Parse(dto.Lactose, LactoseLoad.High),
        SuggestedSubstitution: dto.SuggestedSubstitution is { } s ? ToDomain(s) : null,
        Contains: Traits(dto.Contains),
        MayContain: Traits(dto.MayContain),
        Alternatives: dto.Alternatives is { Count: > 0 } all ? [.. all.Select(ToDomain)] : null,
        CanonicalName: dto.CanonicalName,
        Doses: dto.Doses?.ToDictionary(d => Parse(d.Key, FoodTraits.None), d => Parse(d.Value, DoseClass.Unknown))
            .Where(d => d.Key != FoodTraits.None).ToDictionary(),
        Grams: dto.Grams,
        Gap: dto.Gap is null ? KnowledgeGap.None : Parse(dto.Gap, KnowledgeGap.Unknown),
        Heat: Parse(dto.Heat ?? "", HeatState.Unknown),
        HeatLabile: Traits(dto.HeatLabile),
        Via: dto.Via);

    private static Substitution ToDomain(SubstitutionOutputDto dto) =>
        new(string.Empty, dto.ToDisplay, Parse(dto.Context, CookingContext.Any), Parse(dto.Quality, SubstitutionQuality.Acceptable), dto.Note)
        {
            Remaining = dto.Remaining is { } r
                ? new IngredientLoad(Parse(r.HistamineClass, ToleranceClass.Avoid), r.FreshnessDependent,
                    Parse(r.Lactose, LactoseLoad.High), Traits(r.Contains), Traits(r.MayContain))
                : null,
            LabelCheck = dto.LabelCheck,
            Cooks = dto.Cooks,
            CookedAway = Traits(dto.CookedAway),
        };

    private static StructuralRole ParseRole(string role) => Parse(role, StructuralRole.Supporting);

    private static FoodTraits Traits(IEnumerable<string>? names) =>
        (names ?? []).Aggregate(FoodTraits.None, (all, n) => all | Parse(n, FoodTraits.None));

    private static T Parse<T>(string value, T fallback)
        where T : struct, Enum =>
        Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : fallback;
}
