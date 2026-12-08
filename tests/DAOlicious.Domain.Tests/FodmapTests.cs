namespace DAOlicious.Domain.Tests;

/// <summary>
/// FODMAP groups (wish 8a): fructans, GOS and mannitol are ordinary food traits, and
/// "low FODMAP" means all five trait groups avoided plus the lactose axis.
/// </summary>
public class FodmapTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);

    private static FlaggedIngredient Flag(string name, FoodTraits contains, StructuralRole role, params Substitution[] alternatives) =>
        new(name, role, ToleranceClass.WellTolerated, HistamineMechanisms.None, false, LactoseLoad.None,
            alternatives.FirstOrDefault(), contains, FoodTraits.None, alternatives);

    private static Substitution Sub(string to, FoodTraits remaining = FoodTraits.None) =>
        new("x", to, CookingContext.Any, SubstitutionQuality.Acceptable, "")
        {
            Remaining = new IngredientLoad(ToleranceClass.WellTolerated, false, LactoseLoad.None, remaining, FoodTraits.None),
        };

    [Fact]
    public void Traits_AreTheFiveTraitGroups()
    {
        Assert.Equal(
            FoodTraits.Fructose | FoodTraits.Sorbitol | FoodTraits.Fructans | FoodTraits.Gos | FoodTraits.Mannitol,
            Fodmap.Traits);
    }

    [Fact]
    public void IsLowFodmap_NeedsAllFiveAndLactose()
    {
        var all = Nothing with { LactoseActive = true, Avoid = Fodmap.Traits | FoodTraits.Egg };

        Assert.True(Fodmap.IsLowFodmap(all));
        Assert.False(Fodmap.IsLowFodmap(all with { LactoseActive = false }));
        Assert.False(Fodmap.IsLowFodmap(all with { Avoid = Fodmap.Traits & ~FoodTraits.Gos }));
    }

    [Fact]
    public void Garlic_WithGarlicOil_IsYellow_ForFructans_GreenForOthers()
    {
        var garlic = Flag("Knoblauch", FoodTraits.Fructans, StructuralRole.Supporting, Sub("Knoblauchöl"));
        var fructans = Nothing with { Avoid = FoodTraits.Fructans };

        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate([garlic], fructans).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([garlic], Nothing with { Avoid = FoodTraits.Gluten }).Verdict);
    }

    [Fact]
    public void DefiningOnion_StaysRed_WhenTheSubstituteDoesNotCarryTheDish()
    {
        var onion = Flag("Zwiebel", FoodTraits.Fructans, StructuralRole.Defining);

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([onion], Nothing with { Avoid = FoodTraits.Fructans }).Verdict);
    }

    [Fact]
    public void Lentils_CountOnlyForGos()
    {
        var lentils = Flag("Linsen", FoodTraits.Gos, StructuralRole.Defining);

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([lentils], Nothing with { Avoid = Fodmap.Traits }).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([lentils], Nothing with { Avoid = FoodTraits.Fructans | FoodTraits.Mannitol }).Verdict);
    }
}
