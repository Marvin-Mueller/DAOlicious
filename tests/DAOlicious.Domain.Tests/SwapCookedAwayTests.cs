namespace DAOlicious.Domain.Tests;

file sealed class Profiles(Dictionary<string, IntoleranceProfile> profiles) : IIntoleranceProfileLookup
{
    public IntoleranceProfile? LookupProfile(string canonicalName) => profiles.GetValueOrDefault(canonicalName);

    public string DisplayName(string canonicalName) => canonicalName;
}

file sealed class Swaps(Substitution swap) : ISubstitutionLookup
{
    public Substitution? Find(string canonicalName, CookingContext context) => swap;
}

/// <summary>
/// A substitute takes the heat state of its line (ADR 0071): on a heated line the scorer stores the
/// heat-labile pollen kinds of its remaining load as cooked away; a kind any part brings heat stable
/// never cooks away (stable wins, as in the trait matcher).
/// </summary>
public sealed class SwapCookedAwayTests
{
    private static readonly HistamineProfile Fine = new(ToleranceClass.WellTolerated, HistamineMechanisms.None, false);

    private static IntoleranceProfile Food(FoodTraits contains, FoodTraits labile = FoodTraits.None) =>
        new(Fine, new LactoseProfile(LactoseLoad.None)) { Contains = contains, HeatLabile = labile };

    private static Substitution Swap(string? key, FoodTraits fixes) =>
        new("x", "Ersatz", CookingContext.Any, SubstitutionQuality.Acceptable, "")
        { Fixes = new SubstitutionFixes(false, false, fixes, key) };

    private static Substitution Stored(IntoleranceProfile original, Substitution swap, Dictionary<string, IntoleranceProfile>? more = null)
    {
        var profiles = new Dictionary<string, IntoleranceProfile>(more ?? []) { ["original"] = original };
        var flag = Assert.Single(new RecipeScorer(new Profiles(profiles), new Swaps(swap)).CollectFlags(
            [new RecipeIngredient("2 original", "original", null, StructuralRole.Supporting, CookingContext.Any, HeatState.Heated)]));
        return Assert.Single(flag.Candidates);
    }

    [Fact]
    public void OwnLabileKind_IsCookedAway() =>
        Assert.Equal(FoodTraits.BirchPollenFoods, Stored(
            Food(FoodTraits.Egg), Swap("mus", FoodTraits.Egg),
            new() { ["mus"] = Food(FoodTraits.BirchPollenFoods, FoodTraits.BirchPollenFoods) }).CookedAway);

    [Fact]
    public void OwnStableKind_IsNotCookedAway() =>
        Assert.Equal(FoodTraits.None, Stored(
            Food(FoodTraits.Egg), Swap("soja", FoodTraits.Egg),
            new() { ["soja"] = Food(FoodTraits.BirchPollenFoods) }).CookedAway);

    [Fact]
    public void KindTheSameFoodKeeps_StaysCookedAwayWhenLabile() =>
        Assert.Equal(FoodTraits.BirchPollenFoods, Stored(
            Food(FoodTraits.Gluten | FoodTraits.BirchPollenFoods, FoodTraits.BirchPollenFoods),
            Swap(null, FoodTraits.Gluten)).CookedAway);

    [Fact]
    public void KindTheSameFoodKeeps_IsNotCookedAwayWhenStable() =>
        Assert.Equal(FoodTraits.None, Stored(
            Food(FoodTraits.Gluten | FoodTraits.BirchPollenFoods), Swap(null, FoodTraits.Gluten)).CookedAway);

    [Fact]
    public void StableOwnKind_StillCountsForSomeoneWhoTakesItCooked()
    {
        var swap = Stored(Food(FoodTraits.Egg), Swap("soja", FoodTraits.Egg), new() { ["soja"] = Food(FoodTraits.BirchPollenFoods) });
        var person = new IntoleranceSettings(false, false, true)
        { Avoid = FoodTraits.Egg | FoodTraits.BirchPollenFoods, CookedFine = FoodTraits.BirchPollenFoods };
        var flag = new FlaggedIngredient("original", StructuralRole.Supporting, ToleranceClass.WellTolerated,
            HistamineMechanisms.None, false, LactoseLoad.None, swap, Contains: FoodTraits.Egg, Alternatives: [swap]);

        Assert.True(TraitHeatRule.LeavesProblem(swap, flag, person));
    }
}
