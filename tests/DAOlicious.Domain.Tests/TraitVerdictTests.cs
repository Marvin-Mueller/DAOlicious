namespace DAOlicious.Domain.Tests;

/// <summary>
/// Diets and allergies (ADR 0007): traits make flags problematic per person, and a
/// substitution only counts when its remaining load is fine for everyone at the table.
/// </summary>
public class TraitVerdictTests
{
    private static readonly IntoleranceSettings Nothing = new(false, false, true);
    private static readonly IntoleranceSettings Vegetarian = Nothing with { Diet = Diet.Vegetarian };
    private static readonly IntoleranceSettings Vegan = Nothing with { Diet = Diet.Vegan };
    private static readonly IntoleranceSettings Celiac = Nothing with { Avoid = FoodTraits.Gluten };
    private static readonly IntoleranceSettings LactoseOnly = new(false, true, true);
    private static readonly IntoleranceSettings HistamineOnly = new(true, false, true);

    private static Substitution Sub(string to, IngredientLoad? remaining, bool labelCheck = false) =>
        new("x", to, CookingContext.Any, SubstitutionQuality.Acceptable, "") { Remaining = remaining, LabelCheck = labelCheck };

    private static IngredientLoad Load(
        FoodTraits contains = FoodTraits.None,
        FoodTraits may = FoodTraits.None,
        LactoseLoad lactose = LactoseLoad.None,
        ToleranceClass histamine = ToleranceClass.WellTolerated) =>
        new(histamine, false, lactose, contains, may);

    private static FlaggedIngredient Flag(
        string name,
        FoodTraits contains = FoodTraits.None,
        FoodTraits may = FoodTraits.None,
        LactoseLoad lactose = LactoseLoad.None,
        ToleranceClass histamine = ToleranceClass.WellTolerated,
        StructuralRole role = StructuralRole.Supporting,
        params Substitution[] alternatives) =>
        new(name, role, histamine, HistamineMechanisms.None, false, lactose,
            alternatives.FirstOrDefault(), contains, may, alternatives);

    /// <summary>Milk with three candidates: lactose-free milk (still milk protein), oat drink (gluten), soy drink.</summary>
    private static readonly FlaggedIngredient MilkFlag = Flag("Milch",
        contains: FoodTraits.Milk, lactose: LactoseLoad.High, role: StructuralRole.Defining,
        alternatives:
        [
            Sub("Laktosefreie Milch", Load(contains: FoodTraits.Milk)),
            Sub("Haferdrink", Load(contains: FoodTraits.Gluten)),
            Sub("Sojadrink", Load(contains: FoodTraits.Soy)),
        ]);

    [Theory]
    [InlineData(Diet.Omnivore, FoodTraits.None)]
    [InlineData(Diet.Pescetarian, FoodTraits.Meat | FoodTraits.Pork | FoodTraits.Insects | FoodTraits.AnimalRennet)]
    [InlineData(Diet.Vegetarian, FoodTraits.Meat | FoodTraits.Pork | FoodTraits.Insects | FoodTraits.AnimalRennet | FoodTraits.Fish | FoodTraits.Crustaceans | FoodTraits.Molluscs)]
    public void Diet_ExpandsToTraits(Diet diet, FoodTraits expected) =>
        Assert.Equal(expected, DietRules.Excludes(diet));

    [Fact]
    public void Vegan_ExcludesAllAnimalProducts()
    {
        var vegan = DietRules.Excludes(Diet.Vegan);
        Assert.True(vegan.HasFlag(FoodTraits.Milk | FoodTraits.Egg | FoodTraits.Honey | FoodTraits.Meat | FoodTraits.Fish));
    }

    [Fact]
    public void AllowAnimalRennet_RemovesRennetOnly()
    {
        var relaxed = Vegetarian with { AllowAnimalRennet = true };
        Assert.False(relaxed.EffectiveAvoid.HasFlag(FoodTraits.AnimalRennet));
        Assert.True(relaxed.EffectiveAvoid.HasFlag(FoodTraits.Meat));
    }

    [Fact]
    public void Meat_IsRedForVegetarian_WhenDefiningAndNotReplaceable()
    {
        var steak = Flag("Rumpsteak", contains: FoodTraits.Meat, role: StructuralRole.Defining);

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([steak], Vegetarian).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([steak], LactoseOnly).Verdict);
    }

    [Fact]
    public void LactoseFreeMilk_SolvesLactose_ButNotVegan()
    {
        var forLactose = VerdictRule.Evaluate([MilkFlag], LactoseOnly);
        var forVegan = VerdictRule.Evaluate([MilkFlag], Vegan);

        Assert.Equal("Laktosefreie Milch", forLactose.Flags[0].SuggestedSubstitution?.ToDisplay);
        Assert.Equal("Haferdrink", forVegan.Flags[0].SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void Group_GetsSubstitutionThatWorksForEveryone()
    {
        // Vegan + celiac: oat drink brings gluten, so soy drink is the one for both.
        var result = VerdictRule.Evaluate([MilkFlag], [Vegan, Celiac]);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.Equal("Sojadrink", result.Flags[0].SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void NoCandidateFitsEveryone_DefiningBecomesRed()
    {
        var soyAllergy = Nothing with { Avoid = FoodTraits.Soy };
        var result = VerdictRule.Evaluate([MilkFlag], [Vegan, Celiac, soyAllergy]);

        Assert.Equal(Verdict.Red, result.Verdict);
        Assert.Null(result.Flags[0].SuggestedSubstitution);
    }

    [Fact]
    public void Substitute_KeepsHistamine_IsNoFixForHistaminePerson()
    {
        // Lactose-free crème fraîche: lactose solved, the histamine of the fermentation stays.
        var cremeFraiche = Flag("Crème fraîche",
            contains: FoodTraits.Milk, lactose: LactoseLoad.High, histamine: ToleranceClass.Uncertain,
            role: StructuralRole.Defining,
            alternatives: [Sub("Laktosefreie Crème fraîche", Load(contains: FoodTraits.Milk, histamine: ToleranceClass.Uncertain))]);

        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate([cremeFraiche], LactoseOnly).Verdict);
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([cremeFraiche], HistamineOnly).Verdict);
    }

    [Fact]
    public void MayContain_CountsForAllergy_LabelCheckMakesItYellow()
    {
        var stock = Flag("Gemüsebrühe", may: FoodTraits.Gluten | FoodTraits.Celery, role: StructuralRole.Defining,
            alternatives: [Sub("Gemüsebrühe", Load(), labelCheck: true)]);

        var result = VerdictRule.Evaluate([stock], Celiac);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.True(result.Flags[0].SuggestedSubstitution?.LabelCheck);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([stock], Vegetarian).Verdict);
    }

    [Fact]
    public void LegacySubstitution_WithoutRemaining_StillSolves()
    {
        var legacy = new FlaggedIngredient("Sahne", StructuralRole.Defining, ToleranceClass.WellTolerated,
            HistamineMechanisms.None, false, LactoseLoad.High,
            new Substitution("sahne", "Laktosefreie Sahne", CookingContext.Any, SubstitutionQuality.Equivalent, ""));

        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate([legacy], LactoseOnly).Verdict);
    }

    [Fact]
    public void Concerns_SplitCertainAndUncertainTraits()
    {
        var load = Load(contains: FoodTraits.Gluten | FoodTraits.Soy, may: FoodTraits.Sesame);
        var concerns = VerdictRule.ConcernsFor(load, [Celiac, Nothing with { Avoid = FoodTraits.Sesame }]);

        Assert.Equal(FoodTraits.Gluten, concerns.Traits);
        Assert.Equal(FoodTraits.Sesame, concerns.UncertainTraits);
        Assert.False(concerns.Histamine);
    }

    [Fact]
    public void Combine_TakesWorstOfBoth()
    {
        var combined = Load(contains: FoodTraits.Milk, histamine: ToleranceClass.Uncertain)
            .Combine(Load(may: FoodTraits.Milk | FoodTraits.Soy, lactose: LactoseLoad.Low, histamine: ToleranceClass.Avoid));

        Assert.Equal(ToleranceClass.Avoid, combined.Histamine);
        Assert.Equal(LactoseLoad.Low, combined.Lactose);
        Assert.Equal(FoodTraits.Milk, combined.Contains);
        Assert.Equal(FoodTraits.Soy, combined.MayContain);
    }

    [Fact]
    public void Fructose_AppleCake_IsRedOnlyForWhoAvoidsFructose()
    {
        var apple = Flag("Apfel", contains: FoodTraits.Fructose | FoodTraits.Sorbitol, role: StructuralRole.Defining);
        var fructose = Nothing with { Avoid = FoodTraits.Fructose };

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([apple], fructose).Verdict);
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([apple], Nothing with { Avoid = FoodTraits.Sorbitol }).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([apple], Celiac).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([apple], IntoleranceSettings.Default).Verdict);
    }

    [Fact]
    public void Nickel_TofuCurry_IsRedOnlyForWhoAvoidsNickel()
    {
        var tofu = Flag("Tofu", contains: FoodTraits.Soy | FoodTraits.Nickel, role: StructuralRole.Defining);
        var nickel = Nothing with { Avoid = FoodTraits.Nickel };

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([tofu], nickel).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([tofu], Celiac).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([tofu], IntoleranceSettings.Default).Verdict);
    }

    [Fact]
    public void Salicylates_CinnamonGarnish_MattersOnlyForWhoAvoidsThem()
    {
        var cinnamon = Flag("Zimt", contains: FoodTraits.Salicylates, role: StructuralRole.Garnish);

        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate([cinnamon], Nothing with { Avoid = FoodTraits.Salicylates }).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([cinnamon], IntoleranceSettings.Default).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([cinnamon], Celiac).Verdict);
    }

    [Fact]
    public void Fructose_HoneyWithMapleSyrup_IsYellow_AndNamesTheConcern()
    {
        var honey = Flag("Honig", contains: FoodTraits.Honey | FoodTraits.Fructose, role: StructuralRole.Supporting,
            alternatives: Sub("Ahornsirup", Load()));
        var fructose = Nothing with { Avoid = FoodTraits.Fructose };

        var result = VerdictRule.Evaluate([honey], fructose);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.Equal("Ahornsirup", result.Flags[0].SuggestedSubstitution?.ToDisplay);
        Assert.Equal(FoodTraits.Fructose, VerdictRule.ConcernsFor(honey.Load, [fructose]).Traits);
    }

    [Fact]
    public void Legumes_CoverSoyPeanutAndLupin_ButNotTheOtherWayRound()
    {
        var legumes = Nothing with { Avoid = FoodTraits.Legumes };
        var tofu = Flag("Tofu", contains: FoodTraits.Soy, role: StructuralRole.Defining);
        var lentils = Flag("Linsen", contains: FoodTraits.Legumes, role: StructuralRole.Defining);

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([tofu], legumes).Verdict);
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([lentils], legumes).Verdict);
        Assert.Equal(FoodTraits.Soy, VerdictRule.ConcernsFor(tofu.Load, [legumes]).Traits);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([lentils], Nothing with { Avoid = FoodTraits.Soy | FoodTraits.Peanut }).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([lentils, tofu], IntoleranceSettings.Default).Verdict);
    }

    [Fact]
    public void Legumes_SoyDrinkIsNoSubstituteForWhoAvoidsLegumes()
    {
        var milk = Flag("Milch", contains: FoodTraits.Milk, role: StructuralRole.Defining,
            alternatives: [Sub("Sojadrink", Load(contains: FoodTraits.Soy)), Sub("Reisdrink", Load())]);
        var both = Nothing with { Avoid = FoodTraits.Milk | FoodTraits.Legumes };

        var result = VerdictRule.Evaluate([milk], both);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.Equal("Reisdrink", result.Flags[0].SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void Legumes_MayContain_AsksToCheckTheLabel()
    {
        var curry = Flag("Currypulver", may: FoodTraits.Legumes);
        var concerns = VerdictRule.ConcernsFor(curry.Load, [Nothing with { Avoid = FoodTraits.Legumes }]);

        Assert.Equal(FoodTraits.None, concerns.Traits);
        Assert.Equal(FoodTraits.Legumes, concerns.UncertainTraits);
    }

    [Fact]
    public void AllowAnimalRennet_LeftOnFromVegetarian_DoesNotLiftVeganBlock()
    {
        var vegan = Vegan with { AllowAnimalRennet = true };
        var rennet = Flag("Lab", contains: FoodTraits.AnimalRennet, role: StructuralRole.Defining);

        Assert.False(vegan.RennetAllowed);
        Assert.True(vegan.EffectiveAvoid.HasFlag(FoodTraits.AnimalRennet));
        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([rennet], vegan).Verdict);
        Assert.True((Nothing with { Diet = Diet.Pescetarian, AllowAnimalRennet = true }).RennetAllowed);
    }

    [Fact]
    public void Nightshades_TomatoCarryingTheDish_IsRedOnlyForWhoAvoidsThem()
    {
        var tomato = Flag("Tomate", contains: FoodTraits.Nightshades, role: StructuralRole.Defining);
        var curry = Flag("Currypulver", may: FoodTraits.Nightshades);
        var nightshades = Nothing with { Avoid = FoodTraits.Nightshades };

        Assert.Equal(Verdict.Red, VerdictRule.Evaluate([tomato], nightshades).Verdict);
        Assert.Equal(Verdict.Yellow, VerdictRule.Evaluate([curry], nightshades).Verdict);
        Assert.Equal(Verdict.Green, VerdictRule.Evaluate([tomato, curry], Nothing with { Avoid = FoodTraits.Fructose }).Verdict);
    }

    [Fact]
    public void EveryNamedSingleTrait_HasItsOwnBit()
    {
        // C# accepts duplicate enum values silently; parallel stages picking the same bit
        // would make HasFlag true for the wrong trait.
        var singles = Enum.GetNames<FoodTraits>()
            .Select(Enum.Parse<FoodTraits>)
            .Where(t => long.IsPow2((long)t))
            .Select(t => (long)t)
            .ToList();

        Assert.Equal(singles.Count, singles.Distinct().Count());
    }
}
