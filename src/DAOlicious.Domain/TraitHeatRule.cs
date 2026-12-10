namespace DAOlicious.Domain;

/// <summary>
/// "Cooked is fine" for heat-labile traits (ADR 0071, plan pollen-food-fit stage 2): a line the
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
}
