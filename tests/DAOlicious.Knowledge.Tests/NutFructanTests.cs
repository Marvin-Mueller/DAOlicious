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
    [Theory]
    [InlineData("cashewmilch")]
    [InlineData("cashew-milch")]
    [InlineData("cashewdrink")]
    [InlineData("cashew-drink")]
    [InlineData("cashew drink")]
    public void CashewMilk_MayBringFructansAndGetsNoNutSwap(string name)
    {
        var profile = Kb.LookupProfile(name, name)!;

        Assert.Equal(FoodTraits.None, profile.Contains & (FoodTraits.Fructans | FoodTraits.Gos));
        Assert.True(profile.Contains.HasFlag(FoodTraits.Cashew));
        Assert.All(Kb.FindAll(name, name, CookingContext.RawTopping), s => Assert.True(s.LabelCheck));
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
    [InlineData("pistazien-öl")]
    [InlineData("pistazienkernöl")]
    [InlineData("pistazien-kernöl")]
    [InlineData("pistazienkern-öl")]
    [InlineData("pistazienkern öl")]
    [InlineData("cashewöl")]
    [InlineData("cashew-öl")]
    [InlineData("cashewkernöl")]
    [InlineData("cashewnussöl")]
    [InlineData("pistazienaroma")]
    [InlineData("pistazien-aroma")]
    public void OtherNutsAndTheOil_BringNoFructans(string name)
    {
        var profile = Kb.LookupProfile(name, name)!;

        Assert.Equal(FoodTraits.None, (profile.Contains | profile.MayContain) & (FoodTraits.Fructans | FoodTraits.Gos));
        Assert.True(profile.Contains.HasFlag(FoodTraits.TreeNuts), name);
    }

    /// <summary>The oil spelling must not reach into longer words or over a comma.</summary>
    [Theory]
    [InlineData("pistazien-ölkuchen")]
    [InlineData("pistazien, öl")]
    [InlineData("cashewkerne, öl")]
    public void NutNextToOil_KeepsItsFructans(string name) =>
        Assert.True(Kb.LookupProfile(name, name)!.Contains.HasFlag(FoodTraits.Fructans), name);

    /// <summary>A swap changes one food; what the other one brings is still in the line.</summary>
    [Theory]
    [InlineData("zwiebeln mit cashewkernen", CookingContext.RawTopping)]
    [InlineData("zwiebeln und cashewkerne", CookingContext.RawTopping)]
    [InlineData("pistazien mit röstzwiebeln", CookingContext.RawTopping)]
    [InlineData("cashewkerne mit knoblauch", CookingContext.RawTopping)]
    [InlineData("lauch mit cashewkernen", CookingContext.RawTopping)]
    [InlineData("cashewkerne und pistazien", CookingContext.Baking)]
    [InlineData("zwiebeln und knoblauch", CookingContext.Any)]
    [InlineData("cashewmus mit cashewkernen", CookingContext.Any)]
    public void SwapOfOneFood_LeavesTheFructansOfTheOther(string name, CookingContext context) =>
        Assert.DoesNotContain(Kb.FindAll(name, name, context), SettlesFructans);

    [Theory]
    [InlineData("cashewkerne und pistazien", CookingContext.RawTopping, "Geröstete Kürbiskerne")]
    [InlineData("zwiebeln und schalotten", CookingContext.Any, "Frühlingszwiebelgrün")]
    [InlineData("cashewmus (aus cashewkernen)", CookingContext.Any, "Kürbiskernmus")]
    [InlineData("zwiebeln ohne knoblauch", CookingContext.Any, "Frühlingszwiebelgrün")]
    [InlineData("cashewkerne (ohne pistazien)", CookingContext.Baking, "Macadamianüsse")]
    public void SwapForTheWholeLine_StillSettlesFructans(string name, CookingContext context, string swap) =>
        Assert.Contains(Kb.FindAll(name, name, context), s => s.ToDisplay == swap && SettlesFructans(s));

    private static bool SettlesFructans(Substitution swap) =>
        !swap.LabelCheck && swap.Fixes is { } fixes && fixes.Traits.HasFlag(FoodTraits.Fructans);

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
            SettlesFructans);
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
