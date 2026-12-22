namespace DAOlicious.Domain;

/// <summary>
/// The traffic-light rule, applied to pre-assessed ingredient flags.
///
/// Ingest persists every <em>potentially</em> problematic ingredient as a
/// <see cref="FlaggedIngredient"/> (intrinsic load + structural role + substitution).
/// Which of those flags matter depends on the person's <see cref="IntoleranceSettings"/>,
/// so the verdict is derived here — per person, at runtime — without any knowledge-base
/// lookup or scoring. Pure and deterministic.
///
/// Two axes stay separate: the settings decide <em>whether</em> a flag is problematic
/// (intrinsic load), the role/substitution decide <em>how bad</em> it is (Yellow vs Red).
/// </summary>
public static class VerdictRule
{
    /// <summary>
    /// True when an ingredient with this load could be problematic for <em>some</em> settings.
    /// Ingest persists exactly these ingredients as flags.
    /// </summary>
    public static bool IsCandidate(IntoleranceProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        return profile.Histamine.Class != ToleranceClass.WellTolerated
            || profile.Lactose.Load != LactoseLoad.None
            || (profile.Contains | profile.MayContain) != FoodTraits.None;
    }

    /// <summary>
    /// Determines whether a load is problematic for the given settings.
    ///
    /// Histamine (axis active only):
    ///   - Avoid => always problematic (freshness changes nothing).
    ///   - Uncertain => problematic if the person avoids uncertain ingredients, UNLESS
    ///     FreshnessDependent and AssumeFresh (freshness only mitigates Uncertain, not Avoid).
    ///   - WellTolerated => never problematic.
    ///
    /// Lactose (axis active only):
    ///   - High => problematic.
    ///   - Low => problematic only if the person also avoids residual lactose.
    /// </summary>
    public static bool IsProblematic(
        ToleranceClass histamineClass,
        bool freshnessDependent,
        LactoseLoad lactose,
        IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var histamineProblematic = settings.HistamineActive && histamineClass switch
        {
            ToleranceClass.Avoid => true,
            ToleranceClass.Uncertain =>
                settings.AvoidUncertainHistamine && !(freshnessDependent && settings.AssumeFresh),
            ToleranceClass.WellTolerated => false,
            _ => throw new ArgumentOutOfRangeException(nameof(histamineClass),
                    $"Unknown ToleranceClass value: {histamineClass}"),
        };

        var lactoseProblematic = settings.LactoseActive && lactose switch
        {
            LactoseLoad.High => true,
            LactoseLoad.Low => settings.AvoidLowLactose,
            LactoseLoad.None => false,
            _ => throw new ArgumentOutOfRangeException(nameof(lactose),
                    $"Unknown LactoseLoad value: {lactose}"),
        };

        return histamineProblematic || lactoseProblematic;
    }

    /// <summary>
    /// Whether a load is problematic on any axis: histamine/lactose as above, or a trait the
    /// person avoids (diet or allergy). Product-dependent traits ("may contain") count too:
    /// for an allergy the label decides, so the recipe needs at least a "check label" step.
    /// </summary>
    public static bool IsProblematic(IngredientLoad load, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(settings);
        return IsProblematic(load.Histamine, load.FreshnessDependent, load.Lactose, settings)
            || (load.AnyTraits & settings.EffectiveAvoid) != FoodTraits.None;
    }

    /// <summary>
    /// Whether this flag is problematic for the given settings. The person's own experience
    /// comes first: an ingredient they do not tolerate always counts; one they tolerate (at this
    /// amount, docs/features/personal-thresholds.md) counts only for an avoided trait without a dose (diet, allergy), never
    /// for its histamine or lactose load or a dose-sensitive trait.
    /// </summary>
    public static bool IsProblematic(FlaggedIngredient flag, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(settings);
        var name = NameOf(flag);
        var load = LoadFor(flag, settings);
        return settings.DoesNotTolerate(name)
            || (settings.Tolerates(name, flag.Grams)
                ? (load.AnyTraits & settings.EffectiveAvoid & ~TraitDoseRule.Dosable) != FoodTraits.None
                : IsProblematic(load, settings));
    }

    /// <summary>
    /// The flag's load as it counts for this person: traits the line brings only in a small amount
    /// drop out where the person marked small amounts as fine (ADR 0028), and pollen kinds cooking
    /// removed from a heated line drop out where the person marked cooked food as fine (ADR 0071).
    /// </summary>
    public static IngredientLoad LoadFor(FlaggedIngredient flag, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(settings);
        return Without(flag.Load, SmallLift(flag, settings) | TraitHeatRule.Lifted(flag, settings));
    }

    /// <summary>
    /// Whether the flag would count by the list for someone in the audience but does not, because
    /// it is only a small amount per serving and that person marked small amounts as fine (shown
    /// as a reason, never hidden).
    /// </summary>
    public static bool IsLiftedBySmallAmount(FlaggedIngredient flag, IReadOnlyList<IntoleranceSettings> audience) =>
        IsLiftedBy(flag, audience, SmallLift);

    /// <summary>
    /// Whether the flag would count by the list for someone in the audience but does not, because
    /// the line is heated and that person marked cooked food as fine for its pollen kind (ADR 0071;
    /// shown as a reason, never hidden).
    /// </summary>
    public static bool IsLiftedByCooking(FlaggedIngredient flag, IReadOnlyList<IntoleranceSettings> audience) =>
        IsLiftedBy(flag, audience, TraitHeatRule.Lifted);

    private static bool IsLiftedBy(
        FlaggedIngredient flag, IReadOnlyList<IntoleranceSettings> audience, Func<FlaggedIngredient, IntoleranceSettings, FoodTraits> lift)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(audience);
        return !IsProblematicForAny(flag, audience)
            && audience.Any(s => (lift(flag, s) & flag.Load.AnyTraits) != FoodTraits.None && IsProblematic(flag.Load, s));
    }

    private static FoodTraits SmallLift(FlaggedIngredient flag, IntoleranceSettings settings) =>
        flag.SmallDose & settings.SmallAmountsFine & TraitDoseRule.Dosable;

    /// <summary>The load without the lifted traits.</summary>
    internal static IngredientLoad Without(IngredientLoad load, FoodTraits lifted) =>
        lifted == FoodTraits.None
            ? load
            : load with { Contains = load.Contains & ~lifted, MayContain = load.MayContain & ~lifted };

    /// <summary>
    /// The name the person's own lists are compared with: the canonical name of the recipe line.
    /// Older flags without it match nothing (their display name may already be translated, so
    /// the list and the recipe page could disagree); they get it with the next re-rating.
    /// </summary>
    public static string NameOf(FlaggedIngredient flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return flag.CanonicalName ?? "";
    }

    /// <summary>
    /// Whether the flag would count by the list for someone in the audience but does not,
    /// because that person tolerates it by own experience (shown as a reason, never hidden).
    /// </summary>
    public static bool IsLiftedByOwnExperience(FlaggedIngredient flag, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(audience);
        return !IsProblematicForAny(flag, audience)
            && audience.Any(s => s.Tolerates(NameOf(flag), flag.Grams) && IsProblematic(LoadFor(flag, s), s));
    }

    /// <summary>
    /// The first substitution candidate that solves the problem for everyone in the audience,
    /// or null. A candidate solves it when its remaining load is problematic for nobody;
    /// legacy candidates without a remaining load count as solving (behaviour before ADR 0007).
    /// </summary>
    public static Substitution? ChooseSubstitution(FlaggedIngredient flag, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(audience);
        // "Check the label" keeps the same ingredient, and a substitute someone does not tolerate
        // either ("Laktosefreie Sahne" for "Sahne") is no help for them.
        var personal = audience.Any(settings => settings.DoesNotTolerate(NameOf(flag)));
        return flag.Candidates.FirstOrDefault(s =>
            !(personal && s.LabelCheck)
            && !audience.Any(settings => IsRefused(s, settings))
            && !audience.Any(settings => TraitHeatRule.LeavesProblem(s, flag, settings)));
    }

    /// <summary>
    /// Whether the person does not tolerate the substitute by their own experience. The German name
    /// is matched broadly, names in other languages strictly (<see cref="TasteRule.MatchesTranslated"/>):
    /// "Butter" must not refuse "Sunflower seed butter". Every name counts whatever language is
    /// shown, so the choice and the verdict are the same in all of them.
    /// </summary>
    public static bool IsRefused(Substitution substitute, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(substitute);
        ArgumentNullException.ThrowIfNull(settings);
        return settings.DoesNotTolerate(substitute.ToDisplay)
            || (settings.NotTolerated ?? []).Any(word => substitute.TranslatedNames.Any(name => TasteRule.MatchesTranslated(word, name)));
    }

    /// <summary>
    /// Why a load is problematic for the audience, per axis (for the "why?" view).
    /// Traits are split into certain and product-dependent ones.
    /// </summary>
    public static Concerns ConcernsFor(IngredientLoad load, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(load);
        ArgumentNullException.ThrowIfNull(audience);

        var histamine = audience.Any(s => IsProblematic(load.Histamine, load.FreshnessDependent, LactoseLoad.None, s));
        var lactose = audience.Any(s => IsProblematic(ToleranceClass.WellTolerated, false, load.Lactose, s));
        var avoided = audience.Aggregate(FoodTraits.None, (all, s) => all | s.EffectiveAvoid);
        var certain = load.Contains & avoided;
        return new Concerns(histamine, lactose, certain, load.MayContain & avoided & ~certain);
    }

    /// <summary>
    /// Why a flag is problematic for the audience, with the people's own experience: someone who
    /// tolerates it does not raise its histamine or lactose concern, someone who does not tolerate
    /// it raises <see cref="Concerns.Personal"/>.
    /// </summary>
    public static Concerns ConcernsFor(FlaggedIngredient flag, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(audience);
        var name = NameOf(flag);
        // Per person, so a trait one of them takes in small amounts only counts for the others.
        var each = audience.Select(s => (Settings: s, Concerns: ConcernsFor(OwnLoad(flag, s), [s]))).ToList();
        var traits = each.Aggregate(FoodTraits.None, (all, e) => all | e.Concerns.Traits);
        var uncertain = each.Aggregate(FoodTraits.None, (all, e) => all | e.Concerns.UncertainTraits);
        return new Concerns(
            Histamine: each.Any(e => e.Concerns.Histamine && !e.Settings.Tolerates(name, flag.Grams)),
            Lactose: each.Any(e => e.Concerns.Lactose && !e.Settings.Tolerates(name, flag.Grams)),
            Traits: traits,
            UncertainTraits: uncertain & ~traits,
            Personal: audience.Any(s => s.DoesNotTolerate(name)));
    }

    /// <summary>The flag's load for this person with their own experience: a tolerated line keeps no dose-sensitive trait.</summary>
    private static IngredientLoad OwnLoad(FlaggedIngredient flag, IntoleranceSettings settings)
    {
        var load = LoadFor(flag, settings);
        return settings.Tolerates(NameOf(flag), flag.Grams)
            ? load with { Contains = load.Contains & ~TraitDoseRule.Dosable, MayContain = load.MayContain & ~TraitDoseRule.Dosable }
            : load;
    }

    /// <summary>Whether this flag is problematic for at least one person in the audience.</summary>
    public static bool IsProblematicForAny(FlaggedIngredient flag, IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(audience);
        return audience.Any(s => IsProblematic(flag, s));
    }

    /// <summary>
    /// Severity of a problematic flag: replaceable => Yellow (regardless of role);
    /// not replaceable and Defining => Red; otherwise omittable => Yellow. Several omissions
    /// together can still make the recipe Red (<see cref="LeftOutLimit"/>).
    /// Uses <see cref="FlaggedIngredient.SuggestedSubstitution"/> as the chosen substitution.
    /// </summary>
    public static Verdict ContributionOf(FlaggedIngredient flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return flag.SuggestedSubstitution is null && flag.Role == StructuralRole.Defining
            ? Verdict.Red
            : Verdict.Yellow;
    }

    /// <summary>
    /// How many supporting ingredients may be left out without a substitute before the dish
    /// tastes too different to count as an adaptation ("Wenn es deutlich
    /// anders schmeckt, sollte es Passt nicht werden"). One seasoning less is an adaptation;
    /// soy sauce, mirin, ginger and garlic all gone is another dish. Garnish does not count.
    /// </summary>
    public const int LeftOutLimit = 3;

    /// <summary>
    /// The supporting ingredients the audience leaves out without a substitute, once each;
    /// <see cref="LeftOutLimit"/> or more of them make the recipe Red.
    /// </summary>
    public static IReadOnlyList<FlaggedIngredient> LeftOutSupporting(IEnumerable<FlaggedIngredient> relevant)
    {
        ArgumentNullException.ThrowIfNull(relevant);
        return [.. relevant
            .Where(f => f.SuggestedSubstitution is null && f.Role == StructuralRole.Supporting)
            .DistinctBy(f => f.CanonicalName ?? f.DisplayName, StringComparer.OrdinalIgnoreCase)];
    }

    /// <summary>Evaluates the flags for one person.</summary>
    public static RecipeAssessment Evaluate(IReadOnlyList<FlaggedIngredient> flags, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Evaluate(flags, [settings]);
    }

    /// <summary>
    /// Evaluates the flags for a group of people cooking together: a flag counts as soon as
    /// it is problematic for anyone, so the result equals the strictest individual verdict.
    /// The returned flags are only the relevant ones, in their original order, each with the
    /// substitution that works for the whole audience (or none) as
    /// <see cref="FlaggedIngredient.SuggestedSubstitution"/>.
    /// </summary>
    public static RecipeAssessment Evaluate(
        IReadOnlyList<FlaggedIngredient> flags,
        IReadOnlyList<IntoleranceSettings> audience)
    {
        ArgumentNullException.ThrowIfNull(flags);
        ArgumentNullException.ThrowIfNull(audience);

        var relevant = new List<FlaggedIngredient>();
        var verdict = Verdict.Green;
        var hasUnfixableCore = false;

        foreach (var flag in flags)
        {
            if (!IsProblematicForAny(flag, audience))
            {
                continue;
            }

            var chosen = flag with { Alternatives = flag.Candidates, SuggestedSubstitution = ChooseSubstitution(flag, audience) };
            relevant.Add(chosen);
            var contribution = ContributionOf(chosen);
            if (contribution == Verdict.Red)
            {
                hasUnfixableCore = true;
            }

            if (contribution > verdict)
            {
                verdict = contribution;
            }
        }

        if (verdict != Verdict.Red && LeftOutSupporting(relevant).Count >= LeftOutLimit)
        {
            verdict = Verdict.Red;
            hasUnfixableCore = true;
        }

        return new RecipeAssessment(verdict, hasUnfixableCore, relevant);
    }
}

/// <summary>Why an ingredient is problematic for an audience, per axis.</summary>
public sealed record Concerns(
    bool Histamine,
    bool Lactose,
    /// <summary>Avoided traits the ingredient certainly has.</summary>
    FoodTraits Traits,
    /// <summary>Avoided traits that depend on the product (check the label).</summary>
    FoodTraits UncertainTraits,
    /// <summary>Someone in the audience does not tolerate it by their own experience.</summary>
    bool Personal = false);
