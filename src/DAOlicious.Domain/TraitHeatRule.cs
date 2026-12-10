namespace DAOlicious.Domain;

/// <summary>
/// "Cooked is fine" for heat-labile traits (ADR 0071, docs/features/pollen-food-fit.md): a line the
/// ingest found heated no longer counts for a pollen kind that cooking removes from its food,
/// for a person who marked cooked food as fine for that kind. Pure.
/// </summary>
public static class TraitHeatRule
{
    /// <summary>Traits that can be marked "cooked is fine": the pollen traits, parent included.</summary>
    public const FoodTraits HeatLabile = PollenKinds.All;

    /// <summary>The kinds this person takes cooked: the parent covers its kinds; only avoided ones count.</summary>
    public static FoodTraits CookedFine(IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return PollenKinds.WithKinds(settings.CookedFine & HeatLabile) & PollenKinds.Kinds & settings.EffectiveAvoid;
    }

    /// <summary>The traits of this line that no longer count for this person because cooking removed them.</summary>
    public static FoodTraits Lifted(FlaggedIngredient flag, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return flag.CookedAway & CookedFine(settings);
    }

    /// <summary>
    /// The load a substitute still carries for this person: for the cooked form of the same food
    /// (<see cref="Substitution.Cooks"/>) the line's heat-labile kinds drop out where the person takes
    /// them cooked. null = a legacy candidate without a stored load (counts as solving).
    /// </summary>
    public static IngredientLoad? RemainingFor(Substitution substitution, FlaggedIngredient flag, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(substitution);
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(settings);
        var lifted = substitution.Cooks ? flag.HeatLabile & CookedFine(settings) : FoodTraits.None;
        return substitution.Remaining is { } load && lifted != FoodTraits.None
            ? load with { Contains = load.Contains & ~lifted, MayContain = load.MayContain & ~lifted }
            : substitution.Remaining;
    }
}
