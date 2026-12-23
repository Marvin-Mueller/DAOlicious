using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Sesame seeds sprinkled on top (buns, salads, stir-fries) get toasted pumpkin seeds
/// (sources.md, SEED). Pumpkin seeds are well tolerated on the histamine list while sesame is
/// "uncertain", so the swap fixes histamine too. Drizzled sesame oil gets pumpkin seed oil, gomasio
/// salted pumpkin seeds; the paste shares the tahini swaps.
/// </summary>
public class SesameToppingSubstitutionTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("Sesam zum Bestreuen", "sesam")]
    [InlineData("1 EL schwarzer Sesam", "schwarzer sesam")]
    [InlineData("2 EL Sesamsamen", "sesamsamen")]
    [InlineData("1 EL Sesamkörner", "sesamkörner")]
    [InlineData("Sesamsaat", "sesamsaat")]
    public void SesameOnTop_GetsToastedPumpkinSeeds(string text, string canonical)
    {
        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.RawTopping), s => s.ToDisplay == "Geröstete Kürbiskerne");

        Assert.Equal(CookingContext.RawTopping, swap.Context);
        Assert.Equal(FoodTraits.Sesame, swap.Fixes!.Traits);
        Assert.True(swap.Fixes.Histamine);
        Assert.Equal("kürbiskerne", swap.Fixes.SubstituteKey);
        Assert.True(swap.NotWhenDefining);
    }

    [Theory]
    [InlineData(CookingContext.Any)]
    [InlineData(CookingContext.Baking)]
    [InlineData(CookingContext.Sauce)]
    [InlineData(CookingContext.Searing)]
    public void SesameBelowTheTop_GetsNoSeedSwap(CookingContext context) =>
        Assert.DoesNotContain(Kb.FindAll("sesam", "Sesam", context), s => s.ToDisplay == "Geröstete Kürbiskerne");

    [Theory]
    [InlineData("sesamöl", "Sesamöl zum Beträufeln")]
    [InlineData("geröstetes sesamöl", "1 TL geröstetes Sesamöl")]
    [InlineData("sesam-öl", "1 TL Sesam-Öl")]
    [InlineData("sesam öl", "1 TL Sesam Öl")]
    public void SesameOilDrizzle_GetsPumpkinSeedOil(string canonical, string text)
    {
        Assert.Equal(FoodTraits.Sesame, Kb.LookupProfile(canonical, text)!.Contains & FoodTraits.Sesame);

        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.RawTopping));

        Assert.Equal("Kürbiskernöl", swap.ToDisplay);
        Assert.Equal(FoodTraits.Sesame, swap.Fixes!.Traits);
        Assert.False(swap.Fixes.Histamine); // sesame oil has no histamine reading to settle
        Assert.True(swap.NotWhenDefining);
    }

    [Theory]
    [InlineData(CookingContext.Any)]
    [InlineData(CookingContext.Baking)]
    [InlineData(CookingContext.Sauce)]
    [InlineData(CookingContext.Searing)]
    public void SesameOilThatMayGetHot_GetsNoPumpkinSeedOil(CookingContext context) =>
        Assert.Empty(Kb.FindAll("sesamöl", "2 EL Sesamöl", context));

    [Fact]
    public void SesameNextToAnotherOil_KeepsTheSeedSwap() =>
        Assert.Equal("Geröstete Kürbiskerne",
            Assert.Single(Kb.FindAll("sesam und öl", "Sesam und Öl", CookingContext.RawTopping)).ToDisplay);

    [Theory]
    [InlineData("gomasio", "1 EL Gomasio")]
    [InlineData("gomashio", "1 EL Gomashio")]
    [InlineData("sesamsalz", "1 TL Sesamsalz")]
    [InlineData("sesam-salz", "1 TL Sesam-Salz")]
    public void Gomasio_GetsSaltedPumpkinSeeds(string canonical, string text)
    {
        Assert.Equal(FoodTraits.Sesame, Kb.LookupProfile(canonical, text)!.Contains);

        var swap = Assert.Single(Kb.FindAll(canonical, text, CookingContext.RawTopping));

        Assert.Equal("Geröstete Kürbiskerne mit Salz", swap.ToDisplay);
        Assert.Equal(FoodTraits.Sesame, swap.Fixes!.Traits);
        Assert.True(swap.Fixes.Histamine);
        Assert.Equal("kürbiskerne", swap.Fixes.SubstituteKey);
    }

    [Theory]
    [InlineData("sesam-salzstangen")]
    [InlineData("sesam salzstangen")]
    [InlineData("sesam-salzstange")]
    [InlineData("sesamsalzstangen")]
    public void PretzelSticksWithSesame_AreNotGomasio(string canonical)
    {
        var contains = Kb.LookupProfile(canonical, $"100 g {canonical}")!.Contains;

        Assert.Equal(FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Sesame,
            contains & (FoodTraits.Gluten | FoodTraits.Wheat | FoodTraits.Sesame));
    }

    [Theory]
    [InlineData("sesam-ölsardinen", "Geröstete Kürbiskerne")]
    [InlineData("sesam-salzbutter", "Laktosefreie Butter")]
    public void LongerWordAfterSesame_KeepsItsOwnSwap(string canonical, string swap) =>
        Assert.Contains(Kb.FindAll(canonical, canonical, CookingContext.RawTopping), s => s.ToDisplay == swap);

    [Fact]
    public void SesameOilDrizzle_IsYellowForSesameAllergy()
    {
        var settings = new IntoleranceSettings(false, false, false) with { Avoid = FoodTraits.Sesame };

        var result = new RecipeScorer(Kb, Kb).Score(
            [new RecipeIngredient("1 TL Sesamöl zum Beträufeln", "sesamöl", null, StructuralRole.Supporting, CookingContext.RawTopping)], settings);

        Assert.Equal(Verdict.Yellow, result.Verdict);
        Assert.Equal("Kürbiskernöl", result.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }

    [Theory]
    [InlineData("sesampaste", "Sesampaste")]
    [InlineData("sesammus", "helles Sesammus")]
    public void SesamePaste_SharesTheTahiniSwaps(string canonical, string text)
    {
        var swaps = Kb.FindAll(canonical, text, CookingContext.Any).Where(s => !s.LabelCheck).ToList();

        Assert.Equal(["Sonnenblumenkernmus", "Kürbiskernmus"], swaps.Select(s => s.ToDisplay));
        Assert.All(swaps, s => Assert.True(s.Fixes!.Traits.HasFlag(FoodTraits.Sesame)));
    }

    [Fact]
    public void SaladWithSesameOnTop_IsYellowForSesameAllergy_ButNotWhenSesameDefinesIt()
    {
        var settings = new IntoleranceSettings(false, false, false) with { Avoid = FoodTraits.Sesame };

        var topped = Sesame(StructuralRole.Supporting, settings);
        Assert.Equal(Verdict.Yellow, topped.Verdict);
        Assert.Equal("Geröstete Kürbiskerne", topped.Flags.Single().SuggestedSubstitution?.ToDisplay);
        Assert.Equal(Verdict.Red, Sesame(StructuralRole.Defining, settings).Verdict);
    }

    private static RecipeAssessment Sesame(StructuralRole role, IntoleranceSettings settings) =>
        new RecipeScorer(Kb, Kb).Score(
            [new RecipeIngredient("2 EL Sesam zum Bestreuen", "sesam", null, role, CookingContext.RawTopping)], settings);
}
