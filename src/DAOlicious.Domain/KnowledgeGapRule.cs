namespace DAOlicious.Domain;

/// <summary>
/// Which stored knowledge gaps (ADR 0070) matter for a person: the runtime half of "say what we
/// do not know". Pure comparison of the flag's gap with the settings, no lookup.
/// A gap that counts never lets a recipe stay Green: it becomes Yellow "uncertain" (ADR 0074),
/// never Red, and it never changes a Yellow or Red that the lists decided.
/// </summary>
public static class KnowledgeGapRule
{
    /// <summary>
    /// Whether the line's gap counts for this person: an unknown line for anyone with a setting
    /// (histamine, lactose or an avoided trait), a line missing from the histamine list only with
    /// histamine on, one whose allergens nobody checked only with lactose or an avoided trait,
    /// one of a full ingredient list only for a trait the label need not name.
    /// The person's own experience comes first: a line they marked as tolerated is no gap for
    /// them, one they marked as not tolerated is a problem anyway (not a gap).
    /// </summary>
    /// <param name="flag">The stored line.</param>
    /// <param name="settings">The person.</param>
    /// <param name="lactoseFree">
    /// The product claims to be lactose-free (ADR 0032, item 9): unchecked allergens then count only
    /// for an avoided trait.
    /// </param>
    public static bool Counts(FlaggedIngredient flag, IntoleranceSettings settings, bool lactoseFree = false)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(settings);
        var name = VerdictRule.NameOf(flag);
        return !settings.Tolerates(name, flag.Grams) && !settings.DoesNotTolerate(name) && flag.Gap switch
        {
            KnowledgeGap.Unknown => settings.HistamineActive || AvoidsAny(settings),
            KnowledgeGap.Histamine => settings.HistamineActive,
            KnowledgeGap.Allergens => lactoseFree ? AvoidsATrait(settings) : AvoidsAny(settings),
            KnowledgeGap.Unlabelled => (settings.EffectiveAvoid & ~LabelledTraits.All) != FoodTraits.None,
            KnowledgeGap.None => false,
            _ => false,
        };
    }

    private static bool AvoidsAny(IntoleranceSettings settings) =>
        settings.LactoseActive || AvoidsATrait(settings);

    private static bool AvoidsATrait(IntoleranceSettings settings) => settings.EffectiveAvoid != FoodTraits.None;

    /// <summary>
    /// The gap of a line that names several foods, or of an either-or line: what is open for one
    /// of them is open for the line, and two different open lists leave nothing known.
    /// </summary>
    public static KnowledgeGap Combine(IEnumerable<KnowledgeGap> gaps)
    {
        ArgumentNullException.ThrowIfNull(gaps);
        var open = gaps.Where(g => g != KnowledgeGap.None).Distinct().ToList();
        return open switch
        {
            [] => KnowledgeGap.None,
            [var only] => only,
            _ => KnowledgeGap.Unknown,
        };
    }

    /// <summary>Whether the gap counts for at least one person in the audience (<see cref="Counts"/>).</summary>
    public static bool CountsForAny(FlaggedIngredient flag, IReadOnlyList<IntoleranceSettings> audience, bool lactoseFree = false)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(audience);
        return audience.Any(s => Counts(flag, s, lactoseFree));
    }

    /// <summary>
    /// The recipe verdict with the gaps that count for the audience: Green becomes Yellow and is
    /// marked <see cref="RecipeAssessment.Uncertain"/> when a gap on any line counts for someone
    /// (a garnish too: we cannot say it is harmless). Yellow and Red stay as they are.
    /// </summary>
    public static RecipeAssessment Apply(
        RecipeAssessment assessment,
        IReadOnlyList<FlaggedIngredient> flags,
        IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(assessment);
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(audience);
        return assessment.Verdict == Verdict.Green && flags.Any(f => CountsForAny(f, audience))
            ? assessment with { Verdict = Verdict.Yellow, Uncertain = true }
            : assessment;
    }

    /// <summary>
    /// Evaluates a recipe's stored flags for the audience (<see cref="VerdictRule.Evaluate(IReadOnlyList{FlaggedIngredient}, IReadOnlyList{IntoleranceSettings})"/>)
    /// and applies the gaps (<see cref="Apply"/>). Recipes only: products and menu dishes keep
    /// their own "not sure" rules (ADR 0032, ADR 0033).
    /// </summary>
    public static RecipeAssessment EvaluateRecipe(
        IReadOnlyList<FlaggedIngredient> flags,
        IReadOnlyList<IntoleranceSettings> audience) =>
        Apply(VerdictRule.Evaluate(flags, audience), flags, audience);
}
