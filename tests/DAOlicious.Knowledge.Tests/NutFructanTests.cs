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
    [InlineData("cashewnussdrink")]
    [InlineData("cashewnuss-drink")]
    [InlineData("cashewnussmilch")]
    [InlineData("cashewkernmilch")]
    [InlineData("cashewmilch (aus cashewkernen)")]
    [InlineData("cashewdrink aus gerösteten cashewkernen, ungesüsst")]
    [InlineData("cashew-drink vanille")]
    [InlineData("cashewdrink vanille")]
    public void CashewMilk_MayBringFructansAndGetsNoNutSwap(string name)
    {
        var profile = Kb.LookupProfile(name, name)!;

        Assert.Equal(FoodTraits.None, profile.Contains & (FoodTraits.Fructans | FoodTraits.Gos));
        Assert.True(profile.Contains.HasFlag(FoodTraits.Cashew));
        Assert.All(Kb.FindAll(name, name, CookingContext.RawTopping), s => Assert.True(s.LabelCheck));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Fructans | FoodTraits.Gos));
        Assert.False((profile.Contains | profile.MayContain).HasFlag(FoodTraits.Milk));
    }

    /// <summary>"Pistazienmilch" is often cow's milk with pistachios, a "Pistaziendrink" is not.</summary>
    [Theory]
    [InlineData("pistazienmilch", true)]
    [InlineData("pistazien-milch", true)]
    [InlineData("pistaziendrink", false)]
    [InlineData("pistazien-drink", false)]
    [InlineData("pistaziendrink (aus pistazien)", false)]
    [InlineData("pistazien-drink vanille", false)]
    public void PistachioDrink_MayBringFructans(string name, bool milk)
    {
        var profile = Kb.LookupProfile(name, name)!;

        Assert.Equal(FoodTraits.None, profile.Contains & (FoodTraits.Fructans | FoodTraits.Gos));
        Assert.True(profile.MayContain.HasFlag(FoodTraits.Fructans | FoodTraits.Gos));
        Assert.Equal(milk, profile.Contains.HasFlag(FoodTraits.Milk));
    }

    /// <summary>The drink that replaces the milk leaves the other nuts of the line: they are an allergen.</summary>
    [Theory]
    [InlineData("300 ml Pistazienmilch", true)]
    [InlineData("300 ml Pistazienmilch (oder Mandeln)", true)]
    [InlineData("300 ml Pistazienmilch mit Mandeln", false)]
    [InlineData("Pistazienmilch und Haselnüsse", false)]
    [InlineData("300 ml Pistazienmilch, 1 oder 2 Walnüsse", false)]
    public void SwapOfPistachioMilk_LeavesTheOtherNuts(string text, bool settled)
    {
        var fixes = Kb.FindAll("pistazienmilch", text, CookingContext.Any).Single(s => s.ToDisplay == "Haferdrink").Fixes!.Traits;

        Assert.True(fixes.HasFlag(FoodTraits.Milk));
        Assert.Equal(settled, fixes.HasFlag(FoodTraits.TreeNuts));
    }

    /// <summary>The other way round: seeds for the almonds leave the pistachio milk.</summary>
    [Theory]
    [InlineData("pistazienmilch mit mandeln")]
    [InlineData("mandeln und pistazienmilch")]
    public void SwapOfTheOtherNut_LeavesThePistachioMilk(string name) =>
        Assert.DoesNotContain(
            Kb.FindAll(name, name, CookingContext.RawTopping),
            s => !s.LabelCheck && s.Fixes is { } fixes && fixes.Traits.HasFlag(FoodTraits.TreeNuts));

    /// <summary>The nut drink must not hide the cow's milk of a longer name, of a second food or of an ingredient list.</summary>
    [Theory]
    [InlineData("cashew-milch-shake")]
    [InlineData("cashew-milch-creme")]
    [InlineData("cashew-milch-schokolade")]
    [InlineData("cashew-milch-eis")]
    [InlineData("cashew milch eis")]
    [InlineData("cashew milch")]
    [InlineData("cashewnussmilch-eis")]
    [InlineData("cashewnussmilch schokolade")]
    [InlineData("pistazienmilch-schokolade")]
    [InlineData("pistazienmilchschokolade")]
    [InlineData("cashewdrink (aus cashewkernen und milch)")]
    public void MilkBehindACashew_StaysMilk(string name) =>
        Assert.True(Kb.LookupProfile(name, name)!.Contains.HasFlag(FoodTraits.Milk), name);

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
    [InlineData("cashewaroma")]
    [InlineData("cashew-aroma")]
    [InlineData("pistazienöl (aus pistazien)")]
    [InlineData("cashew-öl nativ")]
    [InlineData("pistazienöl nativ")]
    [InlineData("pistazienkernöl nativ")]
    [InlineData("pistazien-öl nativ extra")]
    [InlineData("pistazien-aroma tropfen")]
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
    [InlineData("pistazienöl mit pistazien")]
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

    /// <summary>Only one food of a choice is cooked, so the other one does not take the swap away.</summary>
    [Theory]
    [InlineData("1 Zwiebel (oder 1 Stange Lauch)", "zwiebel", "Frühlingszwiebelgrün")]
    [InlineData("1 Zwiebel oder 1 Zehe Knoblauch", "zwiebel", "Frühlingszwiebelgrün")]
    [InlineData("1 Zwiebel oder 1,5 Stangen Lauch", "zwiebel", "Frühlingszwiebelgrün")]
    [InlineData("2 Schalotten (alternativ Lauch)", "schalotte", "Frühlingszwiebelgrün")]
    [InlineData("1 rote oder weisse Zwiebel (oder Lauch)", "rote zwiebel", "Frühlingszwiebelgrün")]
    [InlineData("1 Knoblauchzehe (oder Bärlauch)", "knoblauchzehe", "Knoblauchöl")]
    [InlineData("50 g Cashewkerne (oder Pistazien)", "cashewkerne", "Macadamianüsse")]
    [InlineData("50 g Cashewkerne (oder Pistazien)", "cashew", "Macadamianüsse")]
    [InlineData("1 Zwiebel (wahlweise Lauch)", "zwiebel", "Frühlingszwiebelgrün")]
    [InlineData("1 Zwiebel, wahlweise 1 Stange Lauch", "zwiebel", "Frühlingszwiebelgrün")]
    [InlineData("1 Zwiebel, gehackt (bzw. Lauch)", "zwiebel", "Frühlingszwiebelgrün")]
    [InlineData("1 oder 2 Zwiebeln oder Lauch", "zwiebel", "Frühlingszwiebelgrün")]
    [InlineData("1 Zwiebel oder 1 oder 2 Stangen Lauch", "zwiebel", "Frühlingszwiebelgrün")]
    [InlineData("1 Zwiebel oder Lauch oder 1 Knoblauchzehe", "zwiebel", "Frühlingszwiebelgrün")]
    public void AlternativeInTheLine_LeavesTheSwapOfItsFood(string text, string name, string swap) =>
        Assert.Equal([swap], Kb.FindAll(name, text, CookingContext.Any).Where(SettlesFructans).Select(s => s.ToDisplay));

    /// <summary>
    /// What comes along with either food, or with the alternative, is still in the dish. So is a further food
    /// whose amount or kind is left to the cook.
    /// </summary>
    [Theory]
    [InlineData("1 Zwiebel oder Lauch mit Knoblauch", "zwiebel")]
    [InlineData("Zwiebeln (oder Lauch), Knoblauch", "zwiebeln")]
    [InlineData("Zwiebeln (mit Knoblauch oder Bärlauch)", "zwiebeln")]
    [InlineData("1 Zwiebel und/oder Knoblauch", "zwiebel")]
    [InlineData("1 rote oder weisse Zwiebel mit Knoblauch", "rote zwiebel")]
    [InlineData("Petersilie (oder Lauch mit Knoblauch)", "petersilie")]
    [InlineData("50 g Cashewkerne, 1 oder 2 Zwiebeln", "cashewkerne")]
    [InlineData("Cashewkerne mit 1 oder 2 Knoblauchzehen", "cashewkerne")]
    [InlineData("Cashewkerne mit roten oder weissen Zwiebeln", "cashewkerne")]
    [InlineData("Cashewkerne, Zwiebel oder Lauch", "cashewkerne")]
    [InlineData("Cashewkerne (Zwiebel oder Lauch)", "cashewkerne")]
    [InlineData("1 Zwiebel, 1 oder 2 Knoblauchzehen", "zwiebel")]
    [InlineData("1 Zwiebel und 1 oder 2 Knoblauchzehen", "zwiebel")]
    [InlineData("1 Zwiebel mit 1 oder 2 Knoblauchzehen", "zwiebel")]
    [InlineData("1 Zwiebel 1 oder 2 Knoblauchzehen", "zwiebel")]
    [InlineData("1 Zwiebel, eine oder zwei Knoblauchzehen", "zwiebel")]
    [InlineData("Zwiebel, frischer oder getrockneter Knoblauch", "zwiebel")]
    [InlineData("Zwiebel frischer oder getrockneter Knoblauch", "zwiebel")]
    [InlineData("1 Zwiebel, 1 Knoblauchzehe (oder Bärlauch)", "zwiebel")]
    [InlineData("1 Zwiebel, 1 Knoblauchzehe, gehackt, oder Bärlauch", "zwiebel")]
    public void FoodNextToAChoice_KeepsItsFructans(string text, string name) =>
        Assert.DoesNotContain(Kb.FindAll(name, text, CookingContext.Any), SettlesFructans);

    /// <summary>A free-from word behind "wahlweise" is only one of two ways to cook it, as behind "oder".</summary>
    [Theory]
    [InlineData("Mehl (wahlweise glutenfrei)", "mehl", FoodTraits.Gluten)]
    [InlineData("Butter, wahlweise vegan", "butter", FoodTraits.Milk)]
    public void FreeFromAsAChoice_KeepsTheAllergen(string text, string name, FoodTraits trait) =>
        Assert.True(Kb.LookupProfile(name, text)!.Contains.HasFlag(trait));

    /// <summary>The garlic in the name of the dish is the garlic the oil replaces, onions next to it are not.</summary>
    [Theory]
    [InlineData("schnecken in knoblauch-kräuterbutter", true)]
    [InlineData("schnecken mit knoblauch-kräuterbutter", true)]
    [InlineData("schnecken in knoblauch-kräuterbutter mit zwiebeln", false)]
    public void DishNamedAfterItsGarlic_KeepsTheGarlicOil(string name, bool settled) =>
        Assert.Equal(settled, Kb.FindAll(name, name, CookingContext.Any).Any(SettlesFructans));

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
