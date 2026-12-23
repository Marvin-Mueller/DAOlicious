using DAOlicious.Domain;

namespace DAOlicious.Knowledge.Tests;

/// <summary>Cashew and pistachio bring fructans next to GOS (sources.md, FOD); the other nuts do not.</summary>
public class NutFructanTests
{
    private static readonly KnowledgeBase Kb = KnowledgeBase.Create(TestSighi.Load());

    [Theory]
    [InlineData("cashew")]
    [InlineData("cashewkerne")]
    [InlineData("cashewnüsse")]
    [InlineData("cashewnuss")]
    [InlineData("cashewmus")]
    [InlineData("cashewbutter")]
    [InlineData("cashewmehl")]
    [InlineData("cashew-sahne")]
    [InlineData("pistazien")]
    [InlineData("gehackte pistazienkerne")]
    [InlineData("pistazienmus")]
    [InlineData("pistazieneis")]
    public void CashewAndPistachio_BringFructansAndGos(string name) =>
        Assert.True(Kb.LookupProfile(name, name)!.Contains.HasFlag(FoodTraits.Fructans | FoodTraits.Gos), name);

    /// <summary>A plant drink holds few nuts, so its fructans depend on the product, like its GOS.</summary>
    [Fact]
    public void CashewMilk_MayBringFructans()
    {
        var profile = Kb.LookupProfile("cashewmilch", "Cashewmilch")!;

        Assert.False(profile.Contains.HasFlag(FoodTraits.Fructans));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Fructans | FoodTraits.Gos));
    }

    [Theory]
    [InlineData("mandeln")]
    [InlineData("haselnüsse")]
    [InlineData("walnüsse")]
    [InlineData("pekannüsse")]
    [InlineData("paranüsse")]
    [InlineData("macadamianüsse")]
    [InlineData("pistazienöl")]
    public void OtherNutsAndTheOil_BringNoFructans(string name)
    {
        var profile = Kb.LookupProfile(name, name)!;

        Assert.False((profile.Contains | profile.MayContain).HasFlag(FoodTraits.Fructans), name);
    }

    /// <summary>"glutenfrei" takes the fructans of the flour away, never those of the nut.</summary>
    [Theory]
    [InlineData("glutenfreie pistazienkekse", true)]
    [InlineData("glutenfreier cashewkuchen", true)]
    [InlineData("glutenfreie mandelkekse", false)]
    public void GlutenFreeBake_KeepsTheFructansOfItsNut(string name, bool fructans)
    {
        var profile = Kb.LookupProfile(name, name)!;

        Assert.False(profile.Contains.HasFlag(FoodTraits.Gluten));
        Assert.Equal(fructans, profile.Contains.HasFlag(FoodTraits.Fructans));
    }

    /// <summary>A line with flour and nut needs both changed: neither swap settles the fructans alone.</summary>
    [Theory]
    [InlineData("pistazienkekse", CookingContext.Baking)]
    [InlineData("pistazienkekse", CookingContext.RawTopping)]
    [InlineData("cashew-ecken", CookingContext.Baking)]
    [InlineData("cashew-ecken", CookingContext.RawTopping)]
    public void NoSwapOfABake_SettlesTheFructansOfBoth(string name, CookingContext context)
    {
        Assert.DoesNotContain(
            Kb.FindAll(name, name, context),
            s => !s.LabelCheck && s.Fixes is { } fixes && fixes.Traits.HasFlag(FoodTraits.Fructans));
    }

    [Theory]
    [InlineData("50 g Pistazien, gehackt", "pistazie", "Geröstete Kürbiskerne")]
    [InlineData("50 g Cashewkerne", "cashew", "Geröstete Kürbiskerne")]
    public void NutsOnTop_GetASwapForFructansAndGos(string text, string canonical, string swap)
    {
        var line = new RecipeIngredient(text, canonical, null, StructuralRole.Supporting, CookingContext.RawTopping);
        var settings = new IntoleranceSettings(false, false, false) with { Avoid = FoodTraits.Fructans | FoodTraits.Gos };

        var assessment = new RecipeScorer(Kb, Kb).Score([line], settings);

        Assert.Equal(Verdict.Yellow, assessment.Verdict);
        Assert.Equal(swap, assessment.Flags.Single().SuggestedSubstitution?.ToDisplay);
    }
}
