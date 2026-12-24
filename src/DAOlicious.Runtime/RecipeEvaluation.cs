using DAOlicious.Domain;

namespace DAOlicious.Data;

/// <summary>
/// Runtime evaluation of persisted flags for a concrete audience (one person or several
/// people cooking together). No knowledge-base lookup, no scoring — only
/// <see cref="VerdictRule"/> over the flags that ingest wrote.
/// </summary>
public static class RecipeEvaluation
{
    /// <summary>Converts a persisted flag back into the domain record (lenient, conservative on unknown values).</summary>
    public static FlaggedIngredient ToDomain(FlaggedIngredientDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);

        var mechanisms = HistamineMechanisms.None;
        foreach (var name in dto.Mechanisms)
        {
            if (Enum.TryParse<HistamineMechanisms>(name, ignoreCase: true, out var m))
            {
                mechanisms |= m;
            }
        }

        var (contains, mayContain) = LegumeKinds.FromStored(ParseTraits(dto.Contains), ParseTraits(dto.MayContain));
        return new FlaggedIngredient(
            DisplayName: dto.DisplayName,
            Role: ParseOr(dto.Role, StructuralRole.Supporting),
            // Unknown values are treated as problematic so a flag is never silently hidden.
            HistamineClass: ParseOr(dto.HistamineClass, ToleranceClass.Avoid),
            Mechanisms: mechanisms,
            FreshnessDependent: dto.FreshnessDependent,
            Lactose: ParseOr(dto.Lactose, LactoseLoad.High),
            SuggestedSubstitution: dto.SuggestedSubstitution is { } s ? ToDomain(s) : null,
            Contains: contains,
            MayContain: mayContain,
            Alternatives: dto.Alternatives is { Count: > 0 } all ? [.. all.Select(ToDomain)] : null,
            CanonicalName: dto.CanonicalName,
            Doses: ParseDoses(dto.Doses),
            // A negative or zero amount is no amount: it would lift a "tolerated up to" line.
            Grams: dto.Grams is > 0m ? dto.Grams : null,
            // A gap name this app does not know reads as "unknown": never silently "known".
            Gap: dto.Gap is null ? KnowledgeGap.None : ParseOr(dto.Gap, KnowledgeGap.Unknown),
            // Only the exact word "heated" lifts anything: every other value counts as raw.
            Heat: ParseHeat(dto.Heat),
            HeatLabile: ParseTraits(dto.HeatLabile) & PollenKinds.Kinds,
            Via: dto.Via);
    }

    /// <summary>Stored heat state; only the exact words count, anything else reads as unknown (raw).</summary>
    private static HeatState ParseHeat(string? heat) => heat?.Trim().ToUpperInvariant() switch
    {
        "HEATED" => HeatState.Heated,
        "RAW" => HeatState.Raw,
        _ => HeatState.Unknown,
    };

    /// <summary>
    /// Stored amount classes; an unknown trait name is dropped and an unknown class reads as
    /// <see cref="DoseClass.Unknown"/>, so nothing is lifted by a value this app does not understand.
    /// </summary>
    private static Dictionary<FoodTraits, DoseClass>? ParseDoses(IReadOnlyDictionary<string, string>? doses)
    {
        if (doses is not { Count: > 0 })
        {
            return null;
        }

        var result = new Dictionary<FoodTraits, DoseClass>();
        foreach (var (name, value) in doses)
        {
            if (Enum.TryParse<FoodTraits>(name, ignoreCase: false, out var trait) && Enum.IsDefined(trait) && trait != FoodTraits.None)
            {
                result[trait] = ParseOr(value, DoseClass.Unknown);
            }
        }

        return result;
    }

    /// <summary>Converts a persisted substitution (incl. remaining load) into the domain record.</summary>
    public static Substitution ToDomain(SubstitutionDto dto)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return new Substitution(
            FromCanonical: string.Empty,
            ToDisplay: dto.GermanName ?? dto.ToDisplay,
            Context: ParseOr(dto.Context, CookingContext.Any),
            Quality: ParseOr(dto.Quality, SubstitutionQuality.Acceptable),
            Note: dto.Note)
        {
            Remaining = dto.Remaining is { } r ? ToDomain(r) : null,
            TranslatedNames = [.. dto.ToDisplayNames?.Values ?? []],
            LabelCheck = dto.LabelCheck,
            Cooks = dto.Cooks,
            CookedAway = ParseTraits(dto.CookedAway) & PollenKinds.Kinds,
        };
    }

    private static IngredientLoad ToDomain(LoadDto dto)
    {
        var (contains, mayContain) = LegumeKinds.FromStored(ParseTraits(dto.Contains), ParseTraits(dto.MayContain));
        return new IngredientLoad(
            ParseOr(dto.HistamineClass, ToleranceClass.Avoid),
            dto.FreshnessDependent,
            ParseOr(dto.Lactose, LactoseLoad.High),
            contains,
            mayContain);
    }

    /// <summary>Trait names to flags; unknown names (newer data) are ignored.</summary>
    public static FoodTraits ParseTraits(IEnumerable<string>? names) =>
        (names ?? []).Aggregate(FoodTraits.None, (all, name) =>
            Enum.TryParse<FoodTraits>(name, ignoreCase: true, out var t) && Enum.IsDefined(t) ? all | t : all);

    /// <summary>Why the flag is problematic for the audience, per axis (for the "why?" view).</summary>
    public static Concerns ConcernsFor(FlaggedIngredientDto dto, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return VerdictRule.ConcernsFor(ToDomain(dto), audience);
    }

    /// <summary>
    /// Evaluates persisted flags for the audience and returns verdict, unfixable-core marker,
    /// the flags that are relevant for this audience (original order) and whether the verdict is
    /// Yellow only because of lines no list knows (ADR 0074).
    /// </summary>
    public static (Verdict Verdict, bool HasUnfixableCore, IReadOnlyList<FlaggedIngredientDto> Flags, bool Uncertain) Evaluate(
        IReadOnlyList<FlaggedIngredientDto> flags,
        IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(audience);

        var domain = flags.Select(ToDomain).ToList();
        var assessment = KnowledgeGapRule.EvaluateRecipe(domain, audience);
        var relevant = new List<FlaggedIngredientDto>();
        for (var i = 0; i < flags.Count; i++)
        {
            if (!VerdictRule.IsProblematicForAny(domain[i], audience))
            {
                continue;
            }

            relevant.Add(flags[i] with { SuggestedSubstitution = ChosenSubstitution(flags[i], domain[i], audience) });
        }

        return (assessment.Verdict, assessment.HasUnfixableCore, relevant, assessment.Uncertain);
    }

    /// <summary>
    /// Like <see cref="Evaluate(IReadOnlyList{FlaggedIngredientDto}, IReadOnlyList{IntoleranceSettings})"/>,
    /// plus the recipe lines someone does not tolerate by their own experience although ingest
    /// did not flag them (<see cref="WithOwnExperience"/>).
    /// </summary>
    public static (Verdict Verdict, bool HasUnfixableCore, IReadOnlyList<FlaggedIngredientDto> Flags, bool Uncertain) Evaluate(
        IReadOnlyList<FlaggedIngredientDto> flags,
        IReadOnlyList<RecipeIngredientDto> ingredients,
        IReadOnlyList<IntoleranceSettings> audience) =>
        Evaluate(WithOwnExperience(flags, ingredients, audience), audience);

    /// <summary>
    /// The stored flags plus one flag per recipe line that someone in the audience does not
    /// tolerate and that ingest did not flag (no load on the list): its stored role decides
    /// Yellow (leave it out) or Red (defining), no substitute is known. A plain comparison of
    /// names, no knowledge base.
    /// </summary>
    public static IReadOnlyList<FlaggedIngredientDto> WithOwnExperience(
        IReadOnlyList<FlaggedIngredientDto> flags,
        IReadOnlyList<RecipeIngredientDto> ingredients,
        IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(ingredients);
        ArgumentNullException.ThrowIfNull(audience);
        if (!audience.Any(s => s.NotTolerated is { Count: > 0 }))
        {
            return flags;
        }

        // Only lines ingest already flagged are covered; every other line counts on its own, so a
        // second, defining line of the same ingredient still makes the recipe red.
        var flagged = new HashSet<string>(flags.Select(f => f.CanonicalName).OfType<string>(), StringComparer.OrdinalIgnoreCase);
        List<FlaggedIngredientDto> added = [];
        foreach (var line in ingredients)
        {
            var name = line.CanonicalName?.Trim();
            if (string.IsNullOrEmpty(name) || flagged.Contains(name) || !audience.Any(s => s.DoesNotTolerate(name)))
            {
                continue;
            }

            added.Add(new FlaggedIngredientDto(
                // What to buy in the shown language when known, else the canonical (German) name.
                DisplayName: string.IsNullOrWhiteSpace(line.Item) ? char.ToUpperInvariant(name[0]) + name[1..] : line.Item.Trim(),
                Role: line.Role,
                HistamineClass: nameof(ToleranceClass.WellTolerated),
                Mechanisms: [],
                FreshnessDependent: false,
                Lactose: nameof(LactoseLoad.None),
                SuggestedSubstitution: null,
                CanonicalName: name));
        }

        return added.Count == 0 ? flags : [.. flags, .. added];
    }

    /// <summary>
    /// The stored substitution that solves the problem for everyone in the audience, or null
    /// (same choice as <see cref="VerdictRule.ChooseSubstitution"/>, so the recipe page and the
    /// shopping list always name the same substitute).
    /// </summary>
    public static SubstitutionDto? ChosenSubstitution(FlaggedIngredientDto dto, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(dto);
        return ChosenSubstitution(dto, ToDomain(dto), audience);
    }

    internal static SubstitutionDto? ChosenSubstitution(
        FlaggedIngredientDto dto, FlaggedIngredient domain, IReadOnlyList<IntoleranceSettings> audience) =>
        StoredCandidate(dto, domain, VerdictRule.ChooseSubstitution(domain, audience));

    /// <summary>
    /// When no stored substitution works for everyone: the one that helps the most people at the
    /// table, with the positions in the audience it helps and those it does not
    /// (<see cref="PartialSubstitution.Choose"/>). Never changes the verdict.
    /// </summary>
    public static (SubstitutionDto Substitution, IReadOnlyList<int> Helped, IReadOnlyList<int> StillAffected)? PartialSubstitutionFor(
        FlaggedIngredientDto dto, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(dto);
        var domain = ToDomain(dto);
        return PartialSubstitution.Choose(domain, audience) is { } partial
            && StoredCandidate(dto, domain, partial.Substitution) is { } stored
            ? (stored, partial.Helped, partial.StillAffected)
            : null;
    }

    /// <summary>
    /// "Take one portion out" for a flag of the recipe (ADR 0076, <see cref="SplitRule.Offer"/>):
    /// the split point comes from the recipe lines with the flag's canonical name. Every such line
    /// must carry one (a second line of the same food that goes in early would still reach the
    /// portion); the earliest step counts. Null when there is no split for this table, and for a flag
    /// carried from the household's own recipe (ADR 0073): it names a line of that recipe, so leaving
    /// out this recipe's line of the same name would replace the homemade ingredient.
    /// </summary>
    public static (SplitPoint Point, IReadOnlyList<int> Affected, SubstitutionDto? Portion)? SplitOfferFor(
        FlaggedIngredientDto dto, IReadOnlyList<RecipeIngredientDto> lines, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(lines);
        var same = dto.CanonicalName is { Length: > 0 } name
            ? lines.Where(l => string.Equals(l.CanonicalName, name, StringComparison.OrdinalIgnoreCase)).ToList()
            : [];
        if (dto.Via is not null || same.Count == 0 || same.Any(l => l.Split is null))
        {
            return null;
        }

        var point = same.Select(l => l.Split!).MinBy(p => p.Step);
        var domain = ToDomain(dto);
        return SplitRule.Offer(domain, point, audience) is { } offer
            ? (offer.Point, offer.Affected, StoredCandidate(dto, domain, offer.Portion))
            : null;
    }

    /// <summary>
    /// The split the household picked for a flag of the recipe (<see cref="RecipeDetail.SplitPicks"/>,
    /// docs/features/split-portion.md) when this table allows it (<see cref="SplitOfferFor"/>),
    /// with the affected people's share of the dish by their portion weights
    /// (<paramref name="weights"/>, one per person of <paramref name="audience"/>). The share is taken
    /// of <paramref name="total"/>, the portions the amount is scaled for: guests, freezer portions and
    /// a rounded-up portion eat with the others. Null when the line is not split for this table: the
    /// substitute for everyone applies as before.
    /// </summary>
    public static (SplitPoint Point, IReadOnlyList<int> Affected, SubstitutionDto? Portion, double Share)? PickedSplitFor(
        RecipeDetail recipe, FlaggedIngredientDto dto, IReadOnlyList<IntoleranceSettings> audience, IReadOnlyList<double> weights,
        double total = 0)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        ArgumentNullException.ThrowIfNull(dto);
        ArgumentNullException.ThrowIfNull(audience);
        ArgumentNullException.ThrowIfNull(weights);
        var key = string.IsNullOrWhiteSpace(dto.CanonicalName) ? dto.DisplayName : dto.CanonicalName;
        if (recipe.SplitPicks?.Contains(key, StringComparer.OrdinalIgnoreCase) != true
            || SplitOfferFor(dto, recipe.Ingredients, audience) is not { } offer)
        {
            return null;
        }

        double WeightOf(int i)
        {
            return i < weights.Count && weights[i] > 0 ? weights[i] : 1.0;
        }

        var eaten = Math.Max(Enumerable.Range(0, audience.Count).Sum(WeightOf), total);
        return (offer.Point, offer.Affected, offer.Portion, offer.Affected.Sum(WeightOf) / eaten);
    }

    /// <summary>The stored candidate behind a domain candidate (same position in the list).</summary>
    private static SubstitutionDto? StoredCandidate(FlaggedIngredientDto dto, FlaggedIngredient domain, Substitution? candidate)
    {
        var index = candidate is null ? -1 : domain.Candidates.ToList().IndexOf(candidate);
        var candidates = dto.Alternatives is { Count: > 0 } all ? all : Single(dto.SuggestedSubstitution);
        return index >= 0 ? candidates[index] : null;
    }

    /// <summary>True when this evaluated flag alone makes the recipe Red.</summary>
    public static bool Blocks(FlaggedIngredientDto flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return flag.SuggestedSubstitution is null && flag.Role.Equals("defining", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Returns the detail with verdict and flags evaluated for the audience.</summary>
    public static RecipeDetail EvaluatedFor(this RecipeDetail detail, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(detail);
        var (verdict, unfixable, relevant, uncertain) = Evaluate(detail.Flags, detail.Ingredients, audience);
        IReadOnlyList<FlaggedIngredientDto> tolerated =
            [.. detail.Flags.Where(f => VerdictRule.IsLiftedByOwnExperience(ToDomain(f), audience))];
        IReadOnlyList<FlaggedIngredientDto> small =
            [.. detail.Flags.Where(f => VerdictRule.IsLiftedBySmallAmount(ToDomain(f), audience))];
        IReadOnlyList<FlaggedIngredientDto> cooked =
            [.. detail.Flags.Where(f => VerdictRule.IsLiftedByCooking(ToDomain(f), audience))];
        IReadOnlyList<FlaggedIngredientDto> gaps =
            [.. detail.Flags.Where(f => f.Gap is not null && KnowledgeGapRule.CountsForAny(ToDomain(f), audience))];
        return detail with
        {
            Verdict = verdict,
            HasUnfixableCore = unfixable,
            Uncertain = uncertain,
            Flags = relevant,
            ToleratedFlags = tolerated,
            SmallAmountFlags = small,
            CookedFlags = cooked,
            GapFlags = gaps,
            ChosenCandidates = ChosenCandidates(detail.Flags, audience),
        };
    }

    /// <summary>
    /// Per stored flag, the position of the candidate the audience uses (the same choice as the
    /// ingredient list and the shopping list), or null when the flag does not concern anyone or
    /// no candidate works for everyone: then the original line stays.
    /// </summary>
    public static IReadOnlyList<int?> ChosenCandidates(IReadOnlyList<FlaggedIngredientDto> flags, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(audience);
        return [.. flags.Select(dto =>
        {
            var domain = ToDomain(dto);
            if (!VerdictRule.IsProblematicForAny(domain, audience)
                || VerdictRule.ChooseSubstitution(domain, audience) is not { } chosen)
            {
                return (int?)null;
            }

            var index = domain.Candidates.ToList().IndexOf(chosen);
            return index >= 0 ? index : null;
        })];
    }

    /// <summary>
    /// Nutrition of one serving of an evaluated recipe (ADR 0031): the stored values with the
    /// audience's substitutes, divided by <paramref name="servings"/> (the household's correction
    /// first). Null when nothing is stored or the servings are unknown.
    /// </summary>
    public static NutritionPerServing? NutritionPerServing(this RecipeDetail evaluated, int? servings)
    {
        ArgumentNullException.ThrowIfNull(evaluated);
        if (evaluated.Nutrition is not { } stored)
        {
            return null;
        }

        var chosen = evaluated.ChosenCandidates ?? [];
        return NutritionSummary.For(stored, flag => flag >= 0 && flag < chosen.Count ? chosen[flag] : null, servings);
    }

    /// <summary>
    /// True when the audience needs flags that older recipes do not carry: fresh-dependent
    /// "uncertain" histamine (AssumeFresh off), residual lactose, or any avoided food trait
    /// (diet, allergy; flags_version 4). For such people older rows can be rated too mildly
    /// until they are refreshed.
    /// </summary>
    public static bool NeedsFullFlags(IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(audience);
        return audience.Any(s =>
            (s.HistamineActive && s.AvoidUncertainHistamine && !s.AssumeFresh)
            || (s.LactoseActive && s.AvoidLowLactose)
            || s.EffectiveAvoid != FoodTraits.None);
    }

    private static IReadOnlyList<SubstitutionDto> Single(SubstitutionDto? dto) => dto is null ? [] : [dto];

    private static T ParseOr<T>(string? value, T fallback)
        where T : struct, Enum =>
        Enum.TryParse<T>(value, ignoreCase: true, out var parsed) && Enum.IsDefined(parsed) ? parsed : fallback;
}
