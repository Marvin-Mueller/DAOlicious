using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// What the milk, gluten and egg swaps carry themselves for fructose, sorbitol, the FODMAP groups
/// and the pollen kinds (swap-families-fodmap, after the nightshade swaps in #466). These tests pin
/// the current knowledge-base load, not a verified suitability: soy drink and soy yoghurt depend
/// on the product for GOS, apple sauce carries fructose, sorbitol and the birch kind, aquafaba
/// carries GOS. The scorer takes the first swap whose load suits every problem of the person.
/// </summary>
public class SwapFamilyLoadTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    private const FoodTraits Pollen =
        FoodTraits.BirchPollenFoods | FoodTraits.GrassPollenFoods | FoodTraits.MugwortPollenFoods | FoodTraits.RagweedPollenFoods;

    private const FoodTraits Watched = Fodmap.Traits | Pollen;

    private static IntoleranceSettings Avoiding(FoodTraits traits) =>
        new IntoleranceSettings(false, false, true) with { Avoid = traits };

    [Theory]
    [InlineData("Milch", CookingContext.Any, "Haferdrink")]
    [InlineData("Milch", CookingContext.Any, "Mandeldrink")]
    [InlineData("Sahne", CookingContext.Sauce, "Hafer-Kochcreme")]
    [InlineData("Sahne", CookingContext.Sauce, "Kokosmilch (vollfett)")]
    [InlineData("Joghurt", CookingContext.Any, "Kokosjoghurt (natur)")]
    [InlineData("Mehl", CookingContext.Any, "Glutenfreie Mehlmischung")]
    [InlineData("Mehl", CookingContext.Sauce, "Speisestärke")]
    [InlineData("Brot", CookingContext.Any, "Glutenfreies Brot")]
    [InlineData("Nudeln", CookingContext.Any, "Glutenfreie Nudeln")]
    [InlineData("Paniermehl", CookingContext.Any, "Glutenfreies Paniermehl")]
    [InlineData("Eier", CookingContext.Baking, "Gemahlene Leinsamen mit Wasser")]
    public void Swap_HasNoFodmapOrPollenEntry(string ingredient, CookingContext context, string swap) =>
        Assert.Equal(FoodTraits.None, RemainingOf(ingredient, context, swap).AnyTraits & Watched);

    [Theory]
    [InlineData("Milch", "Sojadrink")]
    [InlineData("Joghurt", "Sojajoghurt (natur)")]
    public void SoyDrinkAndYoghurt_DependOnTheProductForGos(string ingredient, string swap)
    {
        var remaining = RemainingOf(ingredient, CookingContext.Any, swap);

        Assert.True(remaining.MayContain.HasFlag(FoodTraits.Gos));
        Assert.True(remaining.Contains.HasFlag(FoodTraits.Soy));
        Assert.True(remaining.Contains.HasFlag(FoodTraits.BirchPollenFoods));
    }

    [Fact]
    public void SoyDrink_RatesLikeSoyMilk()
    {
        var drink = Kb.LookupProfile("sojadrink", "Sojadrink")!.ToLoad();
        var milk = Kb.LookupProfile("sojamilch", "Sojamilch")!.ToLoad();

        Assert.Equal(milk.Contains, drink.Contains);
        Assert.Equal(milk.MayContain, drink.MayContain);
    }

    [Fact]
    public void AppleSauce_CarriesFructoseSorbitolAndBirch() =>
        Assert.Equal(
            FoodTraits.Fructose | FoodTraits.Sorbitol | FoodTraits.BirchPollenFoods,
            RemainingOf("Eier", CookingContext.Baking, "Apfelmus (ungesüsst)").AnyTraits & Watched);

    [Fact]
    public void Aquafaba_CarriesGos() =>
        Assert.Equal(FoodTraits.Gos, RemainingOf("Eier", CookingContext.Baking, "Aquafaba (Kichererbsenwasser)").AnyTraits & Watched);

    [Theory]
    [InlineData("Milch", FoodTraits.Gos, "Haferdrink")]
    [InlineData("Milch", FoodTraits.Gos | FoodTraits.Gluten, "Mandeldrink")]
    [InlineData("Milch", FoodTraits.BirchPollenFoods, "Haferdrink")]
    [InlineData("Milch", FoodTraits.Gluten | FoodTraits.TreeNuts, "Sojadrink")]
    [InlineData("Joghurt", FoodTraits.None, "Sojajoghurt (natur)")]
    [InlineData("Joghurt", FoodTraits.Gos, "Kokosjoghurt (natur)")]
    [InlineData("Joghurt", FoodTraits.Soy, "Kokosjoghurt (natur)")]
    public void MilkAllergyWithASecondProblem_TakesTheSwapThatSuitsBoth(string ingredient, FoodTraits second, string expected)
    {
        var settings = Avoiding(FoodTraits.Milk | second);
        var line = new RecipeIngredient("200 g " + ingredient, ingredient, null, StructuralRole.Supporting, CookingContext.Any);
        var assessment = new RecipeScorer(Kb, Kb).Score([line], settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal(expected, VerdictRule.ChooseSubstitution(assessment.Flags.Single(), [settings])?.ToDisplay);
    }

    [Theory]
    [InlineData(FoodTraits.Fructose | FoodTraits.Sorbitol)]
    [InlineData(FoodTraits.Gos | FoodTraits.Legumes)]
    [InlineData(FoodTraits.BirchPollenFoods)]
    public void EggInBakingWithAFodmapOrPollenProblem_TakesFlaxseed(FoodTraits second)
    {
        var settings = Avoiding(FoodTraits.Egg | second);
        var line = new RecipeIngredient("2 Eier", "Eier", null, StructuralRole.Supporting, CookingContext.Baking);
        var flag = new RecipeScorer(Kb, Kb).Score([line], settings).Flags.Single();

        Assert.Equal("Gemahlene Leinsamen mit Wasser", VerdictRule.ChooseSubstitution(flag, [settings])?.ToDisplay);
    }

    [Theory]
    [InlineData("Brot", "Glutenfreies Brot")]
    [InlineData("Brötchen", "Glutenfreie Brötchen")]
    [InlineData("Roggenbrot", "Glutenfreies Brot")]
    public void GlutenFreeBread_StaysTheSwapForFodmapButNamesTheLabelCheck(string ingredient, string expected)
    {
        // Gluten-free bread may hold inulin or legume flour; a "depends" would block the only bread
        // swap for low FODMAP people, so the note asks to check the label instead (gf-bread-fodmap-hint).
        var settings = Avoiding(FoodTraits.Gluten | Fodmap.Traits);
        var line = new RecipeIngredient("2 Scheiben " + ingredient, ingredient, null, StructuralRole.Supporting, CookingContext.Any);
        var flag = new RecipeScorer(Kb, Kb).Score([line], settings).Flags.Single();
        var swap = VerdictRule.ChooseSubstitution(flag, [settings]);

        Assert.Equal(expected, swap?.ToDisplay);
        Assert.Contains("FODMAP", swap!.Note, StringComparison.Ordinal);
        Assert.Contains("Inulin", swap.Note, StringComparison.Ordinal);
    }

    private static IngredientLoad RemainingOf(string ingredient, CookingContext context, string swap)
    {
        var line = new RecipeIngredient("200 g " + ingredient, ingredient, null, StructuralRole.Supporting, context);
        var flag = new RecipeScorer(Kb, Kb).Score([line], Avoiding(FoodTraits.Milk | FoodTraits.Gluten | FoodTraits.Egg)).Flags.Single();
        var candidate = flag.Candidates.Single(s => s.ToDisplay == swap);
        Assert.NotNull(candidate.Remaining);
        return candidate.Remaining;
    }
}
