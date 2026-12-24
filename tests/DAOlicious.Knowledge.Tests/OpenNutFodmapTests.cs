using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Nuts that name no kind may be cashews or pistachios, the only two with fructans and GOS (sources.md, FOD).</summary>
public class OpenNutFodmapTests
{
    private const FoodTraits CashewFodmaps = FoodTraits.Fructans | FoodTraits.Gos;

    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("nüsse")]
    [InlineData("gemischte nüsse")]
    [InlineData("gemahlene nüsse")]
    [InlineData("nussmischung")]
    [InlineData("studentenfutter")]
    [InlineData("nussmus")]
    [InlineData("nusseis")]
    [InlineData("dukkah")]
    [InlineData("nüsse ohne mandeln")]
    [InlineData("nüsse ohne cashewkerne")]
    [InlineData("nussmischung ohne zwiebeln")]
    [InlineData("nüsse und mandeln")]
    public void NutsWithoutAKind_MayBringFructansAndGos(string name)
    {
        var profile = Kb.LookupProfile(name, name)!;

        Assert.Equal(FoodTraits.None, profile.Contains & CashewFodmaps);
        Assert.Equal(CashewFodmaps, profile.MayContain & CashewFodmaps);
    }

    [Theory]
    [InlineData("nüsse ohne cashewkerne und pistazien")]
    [InlineData("macadamia nüsse")]
    [InlineData("pekan-nüsse")]
    [InlineData("haselnüsse")]
    [InlineData("nussöl")]
    [InlineData("nougat")]
    [InlineData("haselnuss-krokant")]
    [InlineData("muskatnuss")]
    [InlineData("kokosnuss")]
    [InlineData("müsli ohne nüsse")]
    public void NutsThatAreNeither_BringNone(string name)
    {
        var match = TraitMatcher.LoadEmbedded().Match(name);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & FoodTraits.Gos);
    }

    /// <summary>The nuts leave with the "ohne", the fructans of the flour stay.</summary>
    [Fact]
    public void NutCakeWithoutNuts_KeepsOnlyTheFructansOfTheFlour()
    {
        var profile = Kb.LookupProfile("nusskuchen ohne nüsse", "1 Nusskuchen ohne Nüsse")!;

        Assert.True(profile.Contains.HasFlag(FoodTraits.Fructans));
        Assert.False(profile.MayContain.HasFlag(FoodTraits.Gos));
    }

    [Theory]
    [InlineData("nüsse", FoodTraits.Gos, true)]
    [InlineData("nüsse und pistazien", FoodTraits.Gos, true)]
    [InlineData("kichererbsen mit nüssen", FoodTraits.Gos, false)]
    [InlineData("linsen und nüsse", FoodTraits.Gos, false)]
    [InlineData("cashewkerne und linsen", FoodTraits.Gos, false)]
    [InlineData("zwiebeln und nüsse", FoodTraits.Fructans, false)]
    public void SeedsForTheNuts_LeaveWhatTheOtherFoodBrings(string name, FoodTraits trait, bool settled)
    {
        var seeds = Kb.FindAll(name, name, CookingContext.RawTopping).Where(s => s.ToDisplay == "Geröstete Kürbiskerne").ToList();

        Assert.NotEmpty(seeds);
        Assert.All(seeds, s => Assert.Equal(settled, s.Fixes!.Traits.HasFlag(trait)));
    }

    [Theory]
    [InlineData(CookingContext.RawTopping, "Geröstete Kürbiskerne")]
    [InlineData(CookingContext.Baking, null)]
    public void NutsOfARecipe_AreYellowOnLowFodmap(CookingContext context, string? swap)
    {
        var line = new RecipeIngredient("50 g gehackte Nüsse", "nüsse", null, StructuralRole.Supporting, context);
        var settings = new IntoleranceSettings(false, false, false) with { Avoid = CashewFodmaps };

        var assessment = new RecipeScorer(Kb, Kb).Score([line], settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        var chosen = assessment.Flags.Single().SuggestedSubstitution!;
        Assert.True(chosen.LabelCheck || chosen.ToDisplay == swap, chosen.ToDisplay);
    }
}
