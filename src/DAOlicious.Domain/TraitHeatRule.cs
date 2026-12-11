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

    /// <summary>The same line as the ingest would store it cooked: its heat-labile kinds count as cooked away.</summary>
    public static FlaggedIngredient AsCooked(FlaggedIngredient flag)
    {
        ArgumentNullException.ThrowIfNull(flag);
        return flag with { Heat = HeatState.Heated };
    }

    /// <summary>
    /// The load a substitute still carries for this person. For the cooked form of the same food
    /// (<see cref="Substitution.Cooks"/>) that is the line's own per-person load, cooked
    /// (<see cref="VerdictRule.LoadFor"/> of <see cref="AsCooked"/>), so the small-amount lift applies
    /// as for the original and the heat-labile kinds drop out where the person takes them cooked.
    /// Any other substitute takes the heat state of its line: the kinds cooking took away
    /// (<see cref="Substitution.CookedAway"/>) drop out where the person takes them cooked.
    /// null = a legacy candidate without a stored load (counts as solving).
    /// </summary>
    public static IngredientLoad? RemainingFor(Substitution substitution, FlaggedIngredient flag, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(substitution);
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(settings);
        return substitution.Remaining switch
        {
            null => null,
            _ when substitution.Cooks => VerdictRule.LoadFor(AsCooked(flag), settings),
            var load => VerdictRule.Without(load, substitution.CookedAway & CookedFine(settings)),
        };
    }

    /// <summary>
    /// Whether a substitute still leaves a problem for this person by its load. The cooked form of
    /// the same food is rated like the line itself, cooked (<see cref="VerdictRule.IsProblematic(FlaggedIngredient, IntoleranceSettings)"/>),
    /// with the person's own experience of that food; any other substitute by its stored remaining load,
    /// cooked where its line is (<see cref="RemainingFor"/>).
    /// </summary>
    public static bool LeavesProblem(Substitution substitution, FlaggedIngredient flag, IntoleranceSettings settings)
    {
        ArgumentNullException.ThrowIfNull(substitution);
        ArgumentNullException.ThrowIfNull(flag);
        ArgumentNullException.ThrowIfNull(settings);
        return substitution.Remaining is not null
            && (substitution.Cooks
                ? VerdictRule.IsProblematic(AsCooked(flag), settings)
                : VerdictRule.IsProblematic(RemainingFor(substitution, flag, settings)!, settings));
    }
}
