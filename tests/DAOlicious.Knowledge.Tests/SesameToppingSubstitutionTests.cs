using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>
/// Sesame seeds sprinkled on top (buns, salads, stir-fries) get toasted pumpkin seeds
/// (sources.md, SEED). Pumpkin seeds are well tolerated on the histamine list while sesame is
/// "uncertain", so the swap fixes histamine too. Sesame oil and sesame paste have their own
/// entries, so they never get a seed swap for a drizzle; the paste shares the tahini swaps.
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

    [Fact]
    public void SesameOilDrizzle_GetsNoSeedSwap()
    {
        Assert.Equal(FoodTraits.Sesame, Kb.LookupProfile("sesamöl", "Sesamöl zum Beträufeln")!.Contains & FoodTraits.Sesame);
        Assert.DoesNotContain(Kb.FindAll("sesamöl", "Sesamöl zum Beträufeln", CookingContext.RawTopping), s => s.ToDisplay == "Geröstete Kürbiskerne");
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
