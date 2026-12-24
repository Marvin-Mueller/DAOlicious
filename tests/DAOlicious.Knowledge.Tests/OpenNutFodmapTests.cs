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
    [InlineData("nuss-nougat-creme und nüsse")]
    [InlineData("nüsse und krokant")]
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
    [InlineData("nuss-nougat-creme")]
    [InlineData("nuss-nougat")]
    [InlineData("nussnougatcreme")]
    [InlineData("nusskrokant")]
    [InlineData("nuss-krokant")]
    [InlineData("muskatnuss")]
    [InlineData("kokosnuss")]
    [InlineData("müsli ohne nüsse")]
    public void NutsThatAreNeither_BringNone(string name)
    {
        var match = TraitMatcher.LoadEmbedded().Match(name);

        Assert.Equal(FoodTraits.None, (match.Contains | match.MayContain) & FoodTraits.Gos);
    }

    [Fact]
    public void NutBeforeCroquant_StaysAnyNut()
    {
        var match = TraitMatcher.LoadEmbedded().Match("mandel-nuss-krokant");

        Assert.True(match.Contains.HasFlag(FoodTraits.Almond));
        Assert.True(match.MayContain.HasFlag(FoodTraits.Cashew));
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
    [InlineData("edamame und nüsse", FoodTraits.Gos, false)]
    [InlineData("natto und nüsse", FoodTraits.Gos, false)]
    [InlineData("sojajoghurt mit nüssen", FoodTraits.Gos, false)]
    [InlineData("veggiehack und nüsse", FoodTraits.Gos, false)]
    [InlineData("einlegegemüse und nüsse", FoodTraits.Gos, false)]
    [InlineData("einlegegemüse und nüsse", FoodTraits.Fructans, false)]
    [InlineData("dukkah und nüsse", FoodTraits.Gos, false)]
    [InlineData("dukkah und nüsse", FoodTraits.Fructans, false)]
    [InlineData("studentenfutter und nüsse", FoodTraits.Gos, false)]
    [InlineData("studentenfutter und nüsse", FoodTraits.Fructans, false)]
    [InlineData("nüsse und mandeln", FoodTraits.Gos, true)]
    public void SeedsForTheNuts_LeaveWhatTheOtherFoodBrings(string name, FoodTraits trait, bool settled)
    {
        var seeds = Kb.FindAll(name, name, CookingContext.RawTopping).Where(s => s.ToDisplay == "Geröstete Kürbiskerne").ToList();

        Assert.NotEmpty(seeds);
        Assert.All(seeds, s => Assert.Equal(settled, s.Fixes!.Traits.HasFlag(trait)));
    }

    [Theory]
    [InlineData("nussmus", true)]
    [InlineData("nussmus (aus nüssen)", true)]
    [InlineData("nussmus und sojamilch", false)]
    [InlineData("nussmus und sojadrink", false)]
    [InlineData("sojadrink und nussmus", false)]
    [InlineData("sojajoghurt mit nussmus", false)]
    [InlineData("nussmus und nüsse", false)]
    public void PumpkinSeedButterForTheNutButter_LeavesTheGosTheOtherFoodMayBring(string name, bool settled)
    {
        var butter = Kb.FindAll(name, name, CookingContext.Any).Where(s => s.ToDisplay == "Kürbiskernmus").ToList();

        Assert.NotEmpty(butter);
        Assert.All(butter, s => Assert.Equal(settled, s.Fixes!.Traits.HasFlag(FoodTraits.Gos)));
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
