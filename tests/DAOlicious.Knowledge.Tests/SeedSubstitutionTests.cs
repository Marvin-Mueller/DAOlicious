using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Seeds and coconut aminos for nuts, peanut, sesame and soy (sources.md, SEED): ground
/// sunflower seeds for ground almonds and hazelnuts in baking, sunflower seed butter for
/// peanut butter and tahini, coconut aminos for soy sauce. Coconut aminos are fermented, so
/// they never fix histamine. Toasted pumpkin seeds replace whole nuts and peanuts on top
/// (RawTopping), pumpkin seed butter is the second seed butter after sunflower. Pumpkin seeds
/// are well tolerated on the histamine list while most nuts, peanuts and sunflower seeds are
/// not, so the pumpkin seed swaps fix histamine too, ground pumpkin seeds stand next to ground
/// sunflower seeds in baking and replace walnuts there, and macadamia nuts are a histamine-only swap for walnut, hazelnut
/// and cashew (they stay tree nuts).
/// </summary>
public class SeedSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("gemahlene Mandeln", "mandel")]
    [InlineData("Mandelmehl", "mandelmehl")]
    [InlineData("gemahlene Haselnüsse", "haselnuss")]
    [InlineData("Haselnussmehl", "haselnussmehl")]
    public void GroundNutsInBaking_GetSunflowerSeeds(string text, string canonical)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Baking), s => s.ToDisplay == "Gemahlene Sonnenblumenkerne");

        Assert.Equal(SubstitutionQuality.Noticeable, swap.Quality);
        Assert.True(swap.Fixes!.Traits.HasFlag(FoodTraits.TreeNuts));
        Assert.False(swap.Fixes.Traits.HasFlag(FoodTraits.Nickel));
        Assert.False(swap.Fixes.Histamine);
        Assert.True(swap.NotWhenDefining);
    }

    [Theory]
    [InlineData("gemahlene Mandeln", "mandel")]
    [InlineData("Mandelmehl", "mandelmehl")]
    [InlineData("gemahlene Haselnüsse", "haselnuss")]
    [InlineData("Haselnussmehl", "haselnussmehl")]
    public void GroundNutsInBaking_GetGroundPumpkinSeeds_ThatFixHistamineToo(string text, string canonical)
    {
        var swaps = Kb.FindAll(canonical, text, CookingContext.Baking).Where(s => !s.LabelCheck).ToList();
        var pumpkin = Assert.Single(swaps, s => s.ToDisplay == "Gemahlene Kürbiskerne");

        Assert.True(pumpkin.Fixes!.Traits.HasFlag(FoodTraits.TreeNuts));
        Assert.True(pumpkin.Fixes.Histamine);
        Assert.True(pumpkin.NotWhenDefining);
        Assert.True(swaps.FindIndex(s => s.ToDisplay == "Gemahlene Sonnenblumenkerne") < swaps.IndexOf(pumpkin));
    }

    [Theory]
    [InlineData(CookingContext.Any)]
    [InlineData(CookingContext.RawTopping)]
    [InlineData(CookingContext.Sauce)]
    public void NutsOutsideBaking_GetNoGroundSeedSwap(CookingContext context) =>
        Assert.DoesNotContain(Kb.FindAll("mandel", "gemahlene Mandeln", context), s => s.ToDisplay.StartsWith("Gemahlene", StringComparison.Ordinal));

    [Theory]
    [InlineData("tahin", "Tahin", FoodTraits.Sesame)]
    [InlineData("tahini", "Tahini", FoodTraits.Sesame)]
    [InlineData("erdnussbutter", "Erdnussbutter", FoodTraits.Peanut)]
    public void SeedButter_ReplacesPeanutButterAndTahini(string canonical, string text, FoodTraits fixes)
    {
        var swaps = Kb.FindAll(canonical, text, CookingContext.Any).Where(s => !s.LabelCheck).ToList();

        Assert.Equal(["Sonnenblumenkernmus", "Kürbiskernmus"], swaps.Select(s => s.ToDisplay));
        Assert.All(swaps, s => Assert.Equal(fixes, s.Fixes!.Traits));
        Assert.Equal([false, true], swaps.Select(s => s.Fixes!.Histamine));
    }

    [Theory]
    [InlineData("tahin", "Tahin")]
    [InlineData("tahini", "Tahini")]
    [InlineData("sesammus", "helles Sesammus")]
    public void Tahini_IsYellowForHistamine_WithPumpkinSeedButter(string canonical, string text)
    {
        if (!TestSighi.HasFullList)
        {
            return;
        }

        var line = new RecipeIngredient($"2 EL {text}", canonical, null, StructuralRole.Supporting, CookingContext.Sauce);

        var assessment = new RecipeScorer(Kb, Kb).Score([line], new IntoleranceSettings(true, false, false));

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Kürbiskernmus", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Theory]
    [InlineData("gemahlene Walnüsse", "walnuesse")]
    [InlineData("gemahlene Walnüsse", "walnuss")]
    [InlineData("Walnusskerne", "walnusskern")]
    [InlineData("gemahlene Baumnüsse", "baumnuesse")]
    [InlineData("Walnusshälften", "walnusshälfte")]
    [InlineData("Baumnusskerne", "baumnusskern")]
    [InlineData("Baumnusshälften", "baumnusshälfte")]
    [InlineData("Walnussmehl", "walnussmehl")]
    [InlineData("Walnussstücke", "walnussstücke")]
    public void WalnutsInBaking_GetGroundPumpkinSeeds(string text, string canonical)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Baking), s => s.ToDisplay == "Gemahlene Kürbiskerne");

        Assert.True(swap.Fixes!.Traits.HasFlag(FoodTraits.TreeNuts));
        Assert.True(swap.Fixes.Histamine);
        Assert.False(swap.Fixes.Traits.HasFlag(FoodTraits.Nickel));
        Assert.True(swap.NotWhenDefining);
        Assert.DoesNotContain(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == "Gemahlene Kürbiskerne");
    }

    [Fact]
    public void WalnutCake_ForHistamineAndTreeNuts_IsYellow_ButNotWhenTheNutDefinesIt()
    {
        var settings = new IntoleranceSettings(true, false, false) with { Avoid = FoodTraits.TreeNuts };
        RecipeAssessment Cake(StructuralRole role)
        {
            return new RecipeScorer(Kb, Kb).Score(
                [new RecipeIngredient("100 g gemahlene Walnüsse", "walnuesse", null, role, CookingContext.Baking)], settings);
        }

        var supporting = Cake(StructuralRole.Supporting);
        Assert.Equal(Verdict.Yellow, supporting.Verdict);
        Assert.All(supporting.Flags, f => Assert.Equal("Gemahlene Kürbiskerne", f.SuggestedSubstitution?.ToDisplay));
        Assert.Equal(Verdict.Red, Cake(StructuralRole.Defining).Verdict);
    }

    [Theory]
    [InlineData("gehackte Walnüsse", "walnuesse", FoodTraits.TreeNuts, true)]
    [InlineData("Baumnüsse", "baumnuesse", FoodTraits.TreeNuts, true)]
    [InlineData("Haselnüsse", "haselnuesse", FoodTraits.TreeNuts, true)]
    [InlineData("Pistazien", "pistazie", FoodTraits.TreeNuts, false)]
    [InlineData("Cashewkerne", "cashew", FoodTraits.TreeNuts, true)]
    [InlineData("Mandelblättchen", "mandel", FoodTraits.TreeNuts, true)]
    [InlineData("geröstete Erdnüsse", "erdnuesse", FoodTraits.Peanut, true)]
    [InlineData("gemischte Nüsse", "nuesse", FoodTraits.TreeNuts, true)]
    [InlineData("Pecannüsse", "pecannuesse", FoodTraits.TreeNuts, false)]
    [InlineData("Macadamianüsse", "macadamianuesse", FoodTraits.TreeNuts, false)]
    public void WholeNutsOnTop_GetToastedPumpkinSeeds(string text, string canonical, FoodTraits fixes, bool histamine)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.RawTopping), s => s.ToDisplay == "Geröstete Kürbiskerne");

        Assert.Equal(CookingContext.RawTopping, swap.Context);
        Assert.True(swap.Fixes!.Traits.HasFlag(fixes));
        Assert.False(swap.Fixes.Traits.HasFlag(FoodTraits.Nickel));
        Assert.Equal(histamine, swap.Fixes.Histamine);
        Assert.True(swap.NotWhenDefining);
    }

    [Theory]
    [InlineData("gehackte Walnüsse", "walnuesse")]
    [InlineData("Walnusskerne", "walnuss")]
    [InlineData("Baumnüsse", "baumnuesse")]
    [InlineData("geröstete Haselnüsse", "haselnuesse")]
    [InlineData("Cashewkerne", "cashew")]
    [InlineData("Cashewnüsse", "cashewnuesse")]
    public void HistamineNuts_GetMacadamia_ThatStaysATreeNut(string text, string canonical)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == "Macadamianüsse");

        Assert.True(swap.Fixes!.Histamine);
        Assert.False(swap.Fixes.Traits.HasFlag(FoodTraits.TreeNuts));
        Assert.Equal("macadamia", swap.Fixes.SubstituteKey);
        Assert.True(swap.NotWhenDefining);
    }

    [Theory]
    [InlineData("pistazie", "Pistazien")]
    [InlineData("mandel", "Mandeln")]
    [InlineData("erdnuss", "Erdnüsse")]
    public void OtherNuts_GetNoMacadamia(string canonical, string text) =>
        Assert.DoesNotContain(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == "Macadamianüsse");

    [Fact]
    public void WalnutsOnASalad_ForHistamineAndTreeNuts_GetPumpkinSeeds_NeverMacadamia()
    {
        var settings = new IntoleranceSettings(true, false, false) with { Avoid = FoodTraits.TreeNuts };
        var assessment = Walnuts(StructuralRole.Supporting, settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.All(assessment.Flags, f => Assert.Equal("Geröstete Kürbiskerne", f.SuggestedSubstitution?.ToDisplay));
    }

    [Theory]
    [InlineData(CookingContext.Any)]
    [InlineData(CookingContext.Baking)]
    [InlineData(CookingContext.Sauce)]
    public void NutsBelowTheTop_GetNoToastedSeeds(CookingContext context) =>
        Assert.DoesNotContain(Kb.FindAll("walnuss", "Walnüsse", context), s => s.ToDisplay == "Geröstete Kürbiskerne");

    [Fact]
    public void WalnutsOnASalad_AreYellowForTreeNutAllergy_ButNotWhenTheNutDefinesIt()
    {
        var settings = new IntoleranceSettings(false, false, false) with { Avoid = FoodTraits.TreeNuts };
        var assessment = Walnuts(StructuralRole.Supporting, settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Geröstete Kürbiskerne", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
        Assert.Equal(Verdict.Red, Walnuts(StructuralRole.Defining, settings).Verdict);
    }

    [Fact]
    public void PeanutButter_GetsPumpkinSeedButter_WhenSunflowerSeedButterIsNotTolerated()
    {
        var settings = new IntoleranceSettings(false, false, false) with { Avoid = FoodTraits.Peanut, NotTolerated = ["Sonnenblumenkernmus"] };
        var line = new RecipeIngredient("2 EL Erdnussbutter", "erdnussbutter", null, StructuralRole.Supporting, CookingContext.Sauce);

        var assessment = new RecipeScorer(Kb, Kb).Score([line], settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Kürbiskernmus", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Theory]
    [InlineData("mandelbutter", "Mandelbutter", false)]
    [InlineData("mandelmus", "weisses Mandelmus", false)]
    [InlineData("cashewbutter", "Cashewbutter", true)]
    [InlineData("cashewmus", "Cashewmus", true)]
    public void SeedButter_ReplacesAlmondAndCashewButter(string canonical, string text, bool cashew)
    {
        var swaps = Kb.FindAll(canonical, text, CookingContext.Any).Where(s => !s.LabelCheck).ToList();

        Assert.Equal(["Sonnenblumenkernmus", "Kürbiskernmus"], swaps.Select(s => s.ToDisplay));
        var nuts = TreeNutKinds.WithKinds(FoodTraits.TreeNuts);
        Assert.Equal(nuts, swaps[0].Fixes!.Traits);
        Assert.Equal(cashew ? nuts | FoodTraits.Gos | FoodTraits.Fructans : nuts, swaps[1].Fixes!.Traits);
        Assert.False(swaps[0].Fixes!.Histamine);
        Assert.True(swaps[1].Fixes!.Histamine);
    }

    [Theory]
    [InlineData("haselnussmus", "Haselnussmus")]
    [InlineData("haselnussbutter", "Haselnussbutter")]
    [InlineData("nussmus", "Nussmus")]
    public void SeedButter_ReplacesHazelnutButterAndNutButter(string canonical, string text)
    {
        var swaps = Kb.FindAll(canonical, text, CookingContext.Any).Where(s => !s.LabelCheck).ToList();

        Assert.Equal(["Sonnenblumenkernmus", "Kürbiskernmus"], swaps.Select(s => s.ToDisplay));
        Assert.All(swaps, s => Assert.True(s.Fixes!.Traits.HasFlag(FoodTraits.TreeNuts)));
        Assert.False(swaps[0].Fixes!.Histamine);
        Assert.True(swaps[1].Fixes!.Histamine);
    }

    [Fact]
    public void PeanutButter_PumpkinSeedButterFixesHistamine_SunflowerSeedButterDoesNot()
    {
        var swaps = Kb.FindAll("erdnussbutter", "Erdnussbutter", CookingContext.Any).Where(s => !s.LabelCheck).ToList();

        Assert.False(swaps[0].Fixes!.Histamine);
        Assert.True(swaps[1].Fixes!.Histamine);
    }

    [Fact]
    public void AlmondButter_GetsPumpkinSeedButter_WhenSunflowerSeedsAreNotTolerated()
    {
        var line = new RecipeIngredient("2 EL Mandelmus", "mandelmus", null, StructuralRole.Supporting, CookingContext.Sauce);
        var nuts = new IntoleranceSettings(false, false, false) with { Avoid = FoodTraits.TreeNuts };
        var scorer = new RecipeScorer(Kb, Kb);

        Assert.Equal("Sonnenblumenkernmus", scorer.Score([line], nuts).Flags.Single().SuggestedSubstitution?.ToDisplay);
        var assessment = scorer.Score([line], nuts with { NotTolerated = ["Sonnenblumenkerne"] });
        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Kürbiskernmus", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void CashewButter_GetsPumpkinSeedButter_ForGosToo()
    {
        var line = new RecipeIngredient("3 EL Cashewmus", "cashewmus", null, StructuralRole.Supporting, CookingContext.Sauce);
        var settings = new IntoleranceSettings(false, false, false) with { Avoid = FoodTraits.TreeNuts | FoodTraits.Gos };

        var assessment = new RecipeScorer(Kb, Kb).Score([line], settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Kürbiskernmus", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    private static RecipeAssessment Walnuts(StructuralRole role, IntoleranceSettings settings) =>
        new RecipeScorer(Kb, Kb).Score(
            [new RecipeIngredient("50 g Walnüsse, gehackt, zum Bestreuen", "walnuesse", null, role, CookingContext.RawTopping)], settings);

    [Theory]
    [InlineData("sojasauce", "Sojasauce")]
    [InlineData("sojasoße", "Sojasoße")]
    public void SoySauce_GetsCoconutAminos_WithoutHistamineFix(string canonical, string text)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.Any), s => s.ToDisplay == "Kokos-Aminos");

        Assert.Equal(FoodTraits.Soy | FoodTraits.Gluten | FoodTraits.Nickel | FoodTraits.Wheat | FoodTraits.Rye, swap.Fixes!.Traits);
        Assert.False(swap.Fixes.Histamine);
    }

    [Fact]
    public void SoySauce_IsYellowForSoyAllergy()
    {
        var settings = new IntoleranceSettings(false, false, false) with { Avoid = FoodTraits.Soy };
        var line = new RecipeIngredient("2 EL Sojasauce", "Sojasauce", null, StructuralRole.Supporting, CookingContext.Sauce);

        var assessment = new RecipeScorer(Kb, Kb).Score([line], settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal("Kokos-Aminos", assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Fact]
    public void AlmondCake_IsYellowForTreeNutAllergy_ButNotWhenTheNutDefinesIt()
    {
        var settings = new IntoleranceSettings(false, false, false) with { Avoid = FoodTraits.TreeNuts };
        Assert.Equal(Verdict.Yellow, Almonds(StructuralRole.Supporting, settings).Verdict);
        Assert.Equal(Verdict.Red, Almonds(StructuralRole.Defining, settings).Verdict);
    }

    private static RecipeAssessment Almonds(StructuralRole role, IntoleranceSettings settings) =>
        new RecipeScorer(Kb, Kb).Score(
            [new RecipeIngredient("100 g gemahlene Mandeln", "mandel", null, role, CookingContext.Baking)], settings);
}
